using Compze.Internals.UnitOfWork;
using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

sealed partial class LocalTessagingEngine
{
   readonly FatalFailures _fatalFailures;

   ///<summary>The clock of the engine's container, its <see cref="TimeProvider"/>, which the stop's grace, final join and handover budget<br/>
   /// pass on: a test that registers a fake clock ends them by advancing it.</summary>
   readonly TimeProvider _clock;

   readonly IMonitor _stopRequests = IMonitor.New();
   readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
   //Stopped can report a fatal timeout while stopping still owns live scopes and the process lock.
   readonly TaskCompletionSource _stoppingFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
   //Final stop accounting includes failures during cleanup, even after an early public report. Disposal surfaces later failures.
   int _reportedFatalFailureCount;
   volatile StopOperation? _stopping;
   IEndpointLifecycle? _endpointLifecycle;

   ///<summary>Completes after the stopping phases have ended, including when <see cref="Stopped"/> already reported<br/>
   /// a fatal failure. Its final exception also carries any failure from subsequent cleanup.</summary>
   internal Task StoppingFinished => _stoppingFinished.Task;

   internal bool HasReportedFatalFailureBeforeStopCompletion { get; private set; }

   ///<summary>True when a fatal failure in the engine or its endpoint triggered the stop and faulted <see cref="Stopped"/>.</summary>
   internal bool HasStoppedOnInternalFatalFailure => _stopping?.Trigger == StopTrigger.InternalFatalFailure && _stopped.Task.IsFaulted;

   internal bool IsWaitingAfterStopTimeout => _stopping?.IsWaitingAfterTimeout == true;

   ///<summary>Whether the engine's one stop has begun.</summary>
   internal bool HasStopStarted => _stopping != null;

   ///<summary>Whether a handover request started the stop.</summary>
   internal bool HasHandoverStarted => _stopping?.Trigger == StopTrigger.Handover;

   ///<summary>Whether an internal fatal failure started the stop.</summary>
   internal bool HasFatalStopStarted => _stopping?.Trigger == StopTrigger.InternalFatalFailure;

   ///<summary>The attempt of the stop that has begun, or null before one has.</summary>
   internal Task? CurrentStopAttempt => _stopping?.Attempt;

   ///<summary>Stops the engine on the first fatal failure, unless it is disposed first: completes once it has, or once it won't.</summary>
   internal Task StopOnFatalFailureTask { get; }

   ///<summary>Identifies the endpoint or engine in logs, failures and rejection messages.</summary>
   string StopTargetDescription => _endpointLifecycle?.StopTargetDescription ?? "The LocalTessagingEngine of the container";

   ///<summary>Attaches the endpoint's lifecycle once, before shutdown starts.</summary>
   internal void AttachEndpointLifecycle(IEndpointLifecycle endpointLifecycle) => _stopRequests.Locked(() =>
   {
      State.Assert(_endpointLifecycle == null, () => "An endpoint lifecycle is already attached to this engine.");
      State.Assert(_stopping == null, () => "An endpoint lifecycle cannot be attached after shutdown starts.");
      _endpointLifecycle = endpointLifecycle;
   });

   ///<summary>Starts the engine's one stop, recording what started it, unless it was already started, then awaits it.<br/>
   /// Cancelling <paramref name="cancellationToken"/> forces the stop. A stop a disposal starts doesn't wait for the unit of work the<br/>
   /// disposal runs in, if any (<see cref="FindDisposalUnitOfWork"/>).</summary>
   internal async Task StartOrJoinStopAsync(StopTrigger trigger, CancellationToken cancellationToken)
   {
      var stopping = _stopRequests.Locked(() =>
      {
         if(_stopping != null) return _stopping;
         _endpointLifecycle?.OnStopRequested();
         _stopping = new StopOperation(this, trigger, trigger == StopTrigger.Disposal ? FindDisposalUnitOfWork() : null);
         _stopping.Start();
         return _stopping;
      });
      var forcedStopRegistration = cancellationToken.Register(stopping.Force);
      try { await stopping.Attempt.caf(); }
      finally { await forcedStopRegistration.DisposeAsync().caf(); }
   }

   ///<summary>Finds the unit of work in which disposal started. The stop cannot wait for this unit of work<br/>
   /// because it can finish only after disposal. If it already published or sent through this engine,<br/>
   /// <see cref="StopCallerCommitRejection"/> forces it to roll back.</summary>
   UnitOfWorkId? FindDisposalUnitOfWork()
   {
      //refactor: since a plain container's disposal no longer starts the engine's stop, the only disposal that does is an endpoint's,
      //   and Endpoint.DisposeWithinStopTimeoutAsync first asserts that the unit of work it runs in hasn't published or sent through the
      //   engine. So LocalTessagingEngine.StopCallerCommitRejection looks unreachable, and the stop's exclusion of the unit of work it
      //   runs in, in UnitOfWorkAdmission.CloseAsync and TeventObservationDispatcher.StopAsync, may be too. Verify, and remove them.
      var unitOfWork = UnitOfWorkId.OfTheAmbientTransaction();
      if(Admission.HasAdmitted(unitOfWork)) new StopCallerCommitRejection(StopTargetDescription).EnsureEnlistedInAnyAmbientTransaction();
      return unitOfWork;
   }

   async Task StopOnFirstFatalFailureAsync()
   {
      if(await Task.WhenAny(_fatalFailures.FirstReported, _disposed.Task).caf() == _disposed.Task) return;
      this.Log().Critical($"{StopTargetDescription} stopping on a fatal failure");
      await StartOrJoinStopAsync(StopTrigger.InternalFatalFailure, new CancellationToken(canceled: true)).caf(ConfigureAwaitOptions.SuppressThrowing);
   }

   ///<summary>Faults <see cref="Stopped"/> with the fatal failures reported, while the stop's work, which outlived its time, still runs in<br/>
   /// <paramref name="phase"/>. Once: the phases may outlive their final join, and the handover after them its own time.</summary>
   void ReportFatalFailureBeforeStopCompletion(string phase, TimeoutException timeout)
   {
      if(HasReportedFatalFailureBeforeStopCompletion) return;
      var failures = _fatalFailures.Reported;
      HasReportedFatalFailureBeforeStopCompletion = true;
      _stopped.SetException(new StoppedOnFatalFailureException(
         $"{StopTargetDescription} has a fatal failure. Work is still running ({phase}).{(_endpointLifecycle is {} endpointLifecycle ? $" {endpointLifecycle.DescribeRetainedResources(failures)}" : "")}",
         [..failures, timeout]));
   }

   void CompleteStopped(Exception? stoppingFailure)
   {
      var fatalFailures = _fatalFailures.Reported;
      _reportedFatalFailureCount = fatalFailures.Count;
      var failure = fatalFailures.Count == 0 ? stoppingFailure : new StoppedOnFatalFailureException(
         $"{StopTargetDescription} stopped on a fatal failure in its own machinery: {_endpointLifecycle?.FatalStopSummary ?? "it rejects every unit of work that would begin publishing through it."}",
         stoppingFailure is null ? fatalFailures : [..fatalFailures, stoppingFailure]);
      if(failure != null)
      {
         _stoppingFinished.SetException(failure);
         _stopped.TrySetException(failure);
      }
      else
      {
         _stoppingFinished.SetResult();
         _stopped.SetResult();
      }
   }

   ///<summary>What a disposal throws of the failure the stop ended on (<see cref="StoppingFinished"/>). All of it when disposal started<br/>
   /// the stop. Otherwise the call that started it reported it, or <see cref="Stopped"/> did, for a fatal failure the engine stopped<br/>
   /// on by itself: disposal then throws only what the stop failed on after <see cref="Stopped"/> reported a fatal failure while<br/>
   /// work was still running, which nothing else reports. After a timeout, the disposal already threw what<br/>
   /// <paramref name="timedOutAttempt"/> failed on. The release reports only later failures.</summary>
   internal IEnumerable<Exception> GetUnreportedStopFailures(Task? timedOutAttempt = null)
   {
      if(timedOutAttempt != null)
         return GetFailures(_stoppingFinished.Task).Except(GetFailures(HasReportedFatalFailureBeforeStopCompletion ? _stopped.Task : timedOutAttempt));
      if(_stopping._assert().NotNull().Trigger == StopTrigger.Disposal) return _stoppingFinished.Task.Exception?.InnerExceptions ?? [];
      if(!HasReportedFatalFailureBeforeStopCompletion) return [];
      return [..GetFailures(_stoppingFinished.Task).Except(GetFailures(_stopped.Task))];

      static IEnumerable<Exception> GetFailures(Task task) => task.Exception?.Flatten().InnerExceptions ?? [];
   }

   ///<summary>The fatal failures reported after the stop surfaced those before it, which only a disposal reports.</summary>
   internal IEnumerable<Exception> UnreportedFatalFailures => _fatalFailures.Reported.Skip(_reportedFatalFailureCount);

   ///<summary>Disposed by its container: it no longer stops on a fatal failure. Its observers run in scopes of the container, so it<br/>
   /// must have stopped first: else it throws an <see cref="InvalidOperationException"/>. The handover a stop runs disposes the<br/>
   /// endpoint's container within the stop, once the stop's phases have ended. In a plain container, it then throws what only a<br/>
   /// disposal reports of the stop: an endpoint's own disposal reports that. Disposing it again does nothing, as when a container<br/>
   /// tracks it once for each service type it serves.</summary>
   public void Dispose()
   {
      if(!_disposed.TrySetResult()) return;
      State.Assert(StoppingFinished.IsCompleted || HasHandoverStarted,
                   $"{StopTargetDescription} was disposed before it had stopped: its observers run in scopes of its container, which can't begin them once its disposal has begun. Stop it first, with {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}, then dispose its container.");
      if(_endpointLifecycle == null) ThrowUnreportedStopFailures();
   }

   void ThrowUnreportedStopFailures()
   {
      var failures = new FailureGatherer();
      failures.Add(GetUnreportedStopFailures());
      failures.Add(UnreportedFatalFailures);
      failures.ThrowIfAny($"{StopTargetDescription} was disposed with several failures of its stop that no other call reported.");
   }

   ///<summary>Rejects the stop caller's commit during transaction preparation, before any database commits.<br/>
   /// Disposal cannot wait for that unit of work, so it must roll back if it published or sent through this engine.</summary>
   sealed class StopCallerCommitRejection : VolatileTransactionParticipant
   {
      readonly string _stopTarget;

      internal StopCallerCommitRejection(string stopTarget) => _stopTarget = stopTarget;

      protected override void OnPrepare() =>
         throw new InvalidOperationException($"{_stopTarget} was disposed in this unit of work, which has published or sent through it, so its stop couldn't wait for the unit of work, which rolls back: nothing commits through it once its stop has begun. Dispose it once the unit of work has ended.");

      protected override void OnCommit() {}

      protected override void OnRollback() {}
   }
}
