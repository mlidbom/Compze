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

   ///<summary>The clock of the engine's container, its <see cref="TimeProvider"/>, which the stop's grace, final join and hand-over budget<br/>
   /// pass on: a test that registers a fake clock ends them by advancing it.</summary>
   readonly TimeProvider _clock;

   readonly IMonitor _stopRequests = IMonitor.New();
   readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
   //Stopped can report a fatal timeout while stopping still owns live scopes and the process lock.
   readonly TaskCompletionSource _stoppingFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
   //Final stop accounting includes failures during cleanup, even after an early public report. Disposal surfaces later failures.
   int _fatalFailuresSurfacedByStopping;
   volatile Stopping? _stopping;
   IWireOfTheEngine? _wire;

   ///<summary>Completes after the stopping phases have ended, including when <see cref="Stopped"/> already reported<br/>
   /// a fatal failure. Its final exception also carries any failure from subsequent cleanup.</summary>
   internal Task StoppingFinished => _stoppingFinished.Task;

   internal bool ReportedFatalFailureWithWorkStillRunning { get; private set; }

   ///<summary>True once the engine has stopped on a fatal failure of its own machinery, or of its wire's, which started its stop: no<br/>
   /// call reports what it stopped on, only <see cref="Stopped"/> does.</summary>
   internal bool StoppedOnItsOwnFatalFailure => _stopping?.StartedBy == StopStarter.ItsOwnFatalFailure && _stopped.Task.IsFaulted;

   internal bool WaitingAfterStopTimeout => _stopping?.WaitingAfterTimeout == true;

   ///<summary>Whether the engine's one stop has begun.</summary>
   internal bool HasAStopBegun => _stopping != null;

   ///<summary>Whether the engine's one stop has begun as a hand-over to another process, which asked for its endpoint.</summary>
   internal bool HasAHandOverBegun => _stopping?.StartedBy == StopStarter.AHandOver;

   ///<summary>Whether the engine's one stop has begun on a fatal failure of its own machinery, or of its wire's.</summary>
   internal bool HasAFatalStopBegun => _stopping?.StartedBy == StopStarter.ItsOwnFatalFailure;

   ///<summary>The attempt of the stop that has begun, or null before one has.</summary>
   internal Task? AttemptOfTheStopBegun => _stopping?.Attempt;

   ///<summary>Stops the engine on the first fatal failure, unless it is disposed first: completes once it has, or once it won't.</summary>
   internal Task StoppingOnTheFirstFatalFailure { get; }

   ///<summary>What the engine's stop stops, as its log lines, its failures and the refusals of what comes after it name it: its wire's<br/>
   /// endpoint, if it has a wire.</summary>
   string WhatItsStopStops => _wire?.WhatItsStopStops ?? "The LocalTessagingEngine of the container";

   ///<summary>Gives the engine <paramref name="wire"/>, an endpoint's, which its stop then takes down around its own phases. An endpoint<br/>
   /// gives it as it is created, once, before anything has stopped it.</summary>
   internal void AttachTheWire(IWireOfTheEngine wire) => _stopRequests.Locked(() =>
   {
      State.Assert(_wire == null, () => "The engine already has its wire: an engine is given one wire, by the endpoint it is the engine of.");
      State.Assert(_stopping == null, () => "The engine has stopped already, so no wire can be given to it.");
      _wire = wire;
   });

   ///<summary>Starts the engine's one stop, recording what started it, unless it was already started, then awaits it.<br/>
   /// Cancelling <paramref name="cancellationToken"/> forces the stop. A stop a disposal starts doesn't wait for the unit of work the<br/>
   /// disposal runs in, if any (<see cref="TheUnitOfWorkTheDisposalRunsIn"/>).</summary>
   internal async Task StartOrJoinTheStopAsync(StopStarter starter, CancellationToken cancellationToken)
   {
      var stopping = _stopRequests.Locked(() =>
      {
         if(_stopping != null) return _stopping;
         _wire?.OnStopRequested();
         _stopping = new Stopping(this, starter, starter == StopStarter.Disposal ? TheUnitOfWorkTheDisposalRunsIn() : null);
         _stopping.Start();
         return _stopping;
      });
      var force = cancellationToken.Register(stopping.Force);
      try { await stopping.Attempt.caf(); }
      finally { await force.DisposeAsync().caf(); }
   }

   ///<summary>The unit of work an endpoint's disposal runs in, if any, as when its owner disposes it while that work still runs: a<br/>
   /// stop the disposal starts can't wait for it, since it ends only after the disposal. If it has published or sent through<br/>
   /// the engine, its commit is refused (<see cref="RefusalOfTheCommitOfTheUnitOfWorkTheStopRunsIn"/>), so it rolls back: nothing<br/>
   /// commits through the engine after its stop has begun.</summary>
   UnitOfWorkId? TheUnitOfWorkTheDisposalRunsIn()
   {
      //refactor: since a plain container's disposal no longer starts the engine's stop, the only disposal that does is an endpoint's,
      //   and Endpoint.DisposeWithinStopTimeoutAsync first asserts that the unit of work it runs in hasn't published or sent through the
      //   engine. So RefusalOfTheCommitOfTheUnitOfWorkTheStopRunsIn looks unreachable, and the stop's exclusion of the unit of work it
      //   runs in, in AdmissionOfUnitsOfWork.CloseAsync and TeventObservationDispatcher.StopAsync, may be too. Verify, and remove them.
      var unitOfWork = UnitOfWorkId.OfTheAmbientTransaction();
      if(Admission.HasAdmitted(unitOfWork)) new RefusalOfTheCommitOfTheUnitOfWorkTheStopRunsIn(WhatItsStopStops).EnsureEnlistedInAnyAmbientTransaction();
      return unitOfWork;
   }

   async Task StopOnTheFirstFatalFailureAsync()
   {
      if(await Task.WhenAny(_fatalFailures.FirstReported, _disposed.Task).caf() == _disposed.Task) return;
      this.Log().Critical($"{WhatItsStopStops} stopping on a fatal failure");
      await StartOrJoinTheStopAsync(StopStarter.ItsOwnFatalFailure, new CancellationToken(canceled: true)).caf(ConfigureAwaitOptions.SuppressThrowing);
   }

   ///<summary>Faults <see cref="Stopped"/> with the fatal failures reported, while the stop's work, which outlived its time, still runs in<br/>
   /// <paramref name="phase"/>. Once: the phases may outlive their final join, and the hand-over after them its own time.</summary>
   void ReportFatalFailureWithWorkStillRunning(string phase, TimeoutException timeout)
   {
      if(ReportedFatalFailureWithWorkStillRunning) return;
      var failures = _fatalFailures.Reported;
      ReportedFatalFailureWithWorkStillRunning = true;
      _stopped.SetException(new StoppedOnFatalFailureException(
         $"{WhatItsStopStops} has a fatal failure. Work is still running ({phase}).{(_wire is {} wire ? $" {wire.DescribeWhatItStillHolds(failures)}" : "")}",
         [..failures, timeout]));
   }

   void CompleteStopped(Exception? stoppingFailure)
   {
      var fatalFailures = _fatalFailures.Reported;
      _fatalFailuresSurfacedByStopping = fatalFailures.Count;
      var failure = fatalFailures.Count == 0 ? stoppingFailure : new StoppedOnFatalFailureException(
         $"{WhatItsStopStops} stopped on a fatal failure in its own machinery: {_wire?.WhatItsFatalStopDid ?? "it refuses every unit of work that would begin publishing through it."}",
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
   internal IEnumerable<Exception> WhatOnlyDisposalReportsOfTheStop(Task? timedOutAttempt = null)
   {
      if(timedOutAttempt != null)
         return FailuresIn(_stoppingFinished.Task).Except(FailuresIn(ReportedFatalFailureWithWorkStillRunning ? _stopped.Task : timedOutAttempt));
      if(_stopping._assert().NotNull().StartedBy == StopStarter.Disposal) return _stoppingFinished.Task.Exception?.InnerExceptions ?? [];
      if(!ReportedFatalFailureWithWorkStillRunning) return [];
      return [..FailuresIn(_stoppingFinished.Task).Except(FailuresIn(_stopped.Task))];

      static IEnumerable<Exception> FailuresIn(Task task) => task.Exception?.Flatten().InnerExceptions ?? [];
   }

   ///<summary>The fatal failures reported after the stop surfaced those before it, which only a disposal reports.</summary>
   internal IEnumerable<Exception> FatalFailuresTheStopDidNotSurface => _fatalFailures.Reported.Skip(_fatalFailuresSurfacedByStopping);

   ///<summary>Disposed by its container: it no longer stops on a fatal failure. Its observers run in scopes of the container, so it<br/>
   /// must have stopped first: else it throws an <see cref="InvalidOperationException"/>. The hand-over a stop runs disposes the<br/>
   /// endpoint's container within the stop, once the stop's phases have ended. In a plain container, it then throws what only a<br/>
   /// disposal reports of the stop: an endpoint's own disposal reports that. Disposing it again does nothing, as when a container<br/>
   /// tracks it once for each service type it serves.</summary>
   public void Dispose()
   {
      if(!_disposed.TrySetResult()) return;
      State.Assert(StoppingFinished.IsCompleted || HasAHandOverBegun,
                   $"{WhatItsStopStops} was disposed before it had stopped: its observers run in scopes of its container, which can't begin them once its disposal has begun. Stop it first, with {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}, then dispose its container.");
      if(_wire == null) ThrowWhatOnlyDisposalReportsOfTheStop();
   }

   void ThrowWhatOnlyDisposalReportsOfTheStop()
   {
      var failures = new FailureGatherer();
      failures.Add(WhatOnlyDisposalReportsOfTheStop());
      failures.Add(FatalFailuresTheStopDidNotSurface);
      failures.ThrowIfAny($"{WhatItsStopStops} was disposed with several failures of its stop that no other call reported.");
   }

   ///<summary>Refuses the commit of the unit of work a disposal's stop runs in, which has published or sent through the engine: it is<br/>
   /// enlisted in that unit of work's transaction, whose commit asks it, before the transaction's databases commit, whether the<br/>
   /// transaction may commit. So the unit of work rolls back, with an exception that says why.</summary>
   sealed class RefusalOfTheCommitOfTheUnitOfWorkTheStopRunsIn : VolatileTransactionParticipant
   {
      readonly string _whatTheStopStops;

      internal RefusalOfTheCommitOfTheUnitOfWorkTheStopRunsIn(string whatTheStopStops) => _whatTheStopStops = whatTheStopStops;

      protected override void OnPrepare() =>
         throw new InvalidOperationException($"{_whatTheStopStops} was disposed in this unit of work, which has published or sent through it, so its stop couldn't wait for the unit of work, which rolls back: nothing commits through it once its stop has begun. Dispose it once the unit of work has ended.");

      protected override void OnCommit() {}

      protected override void OnRollback() {}
   }
}
