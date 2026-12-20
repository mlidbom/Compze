using Compze.Internals.Logging;
using Compze.Internals.TransactionsBX;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

sealed partial class LocalTessagingEngine
{
   ///<summary>What started the engine's one stop, which decides what reports the failure the stop ends on.</summary>
   internal enum StopTrigger
   {
      ///<summary>A call of the stop, which throws what the stop fails on: the owner's call, or one of an endpoint's start or of its<br/>
      /// host's.</summary>
      ExplicitStop,

      ///<summary>A disposal, an endpoint's own or its host's, which throws what the stop fails on.</summary>
      Disposal,

      ///<summary>A fatal failure in the engine or its endpoint. <see cref="LocalTessagingEngine.Stopped"/> reports the failure.</summary>
      InternalFatalFailure,

      ///<summary>Another process requested the endpoint. After the stop phases finish, the engine disposes the<br/>
      /// container and releases the process lock within <see cref="StopOperation.HandoverTimeout"/> or the remaining<br/>
      /// final join time. <see cref="LocalTessagingEngine.Stopped"/> reports failures.</summary>
      Handover
   }

   ///<summary>Runs the engine and endpoint stop phases. When the grace period expires, the engine forces the stop<br/>
   /// and waits for a final join. A timeout ends the caller's wait even if work still holds resources such as<br/>
   /// the process lock. Handover follows the stop phases and shares the final join on a forced stop.<br/>
   /// All timeouts use <see cref="LocalTessagingEngine._clock"/>.</summary>
#pragma warning disable CA1001 // FinishAsync disposes the stop source only after its work and cancellation callbacks finish.
   internal sealed class StopOperation
   {
#pragma warning restore CA1001
      static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(30);
      static readonly TimeSpan FinalJoinDuration = TimeSpan.FromSeconds(5);

      ///<summary>How long a stop that hands the endpoint over gives the handover, once its phases have ended: the disposal of the endpoint's<br/>
      /// container, which waits for writes still under way, such as a memory image state store's, then the release of its process lock.<br/>
      /// Apart from the phases' grace, so that a handover whose disposal is slow but succeeds reports no failure. A forced stop gives it<br/>
      /// no more than its final join.</summary>
      internal static readonly TimeSpan HandoverTimeout = TimeSpan.FromMinutes(2);
      readonly LocalTessagingEngine _engine;
      readonly IMonitor _signals = IMonitor.New();
      readonly CancellationTokenSource _abortDrain = new();
      readonly TaskCompletionSource _forced = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly TaskCompletionSource _attempt = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly FailureGatherer _failures = new();
      Task _cancellationCallbacks = Task.CompletedTask;
      bool _phasesCompleted;
      readonly StopTimeline _timeline = new("waiting for its stopping work to start");
      readonly UnitOfWorkId? _stopCallerUnitOfWork;

      ///<summary>The one stop of <paramref name="engine"/>, which <paramref name="trigger"/> started, and which doesn't wait for<br/>
      /// <paramref name="stopCallerUnitOfWork"/>, if any, since that can end only after the stop has.</summary>
      internal StopOperation(LocalTessagingEngine engine, StopTrigger trigger, UnitOfWorkId? stopCallerUnitOfWork)
      {
         _engine = engine;
         Trigger = trigger;
         _stopCallerUnitOfWork = stopCallerUnitOfWork;
      }

      internal StopTrigger Trigger { get; }

      //A retry gets the final outcome once both the public report and the independent writer joins are complete.
      internal Task Attempt => _engine.Stopped.IsCompleted && _engine.StoppingFinished.IsCompleted ? _engine.StoppingFinished : _attempt.Task;
      internal bool IsWaitingAfterTimeout => _attempt.Task.IsCompleted && !_engine.StoppingFinished.IsCompleted;

      ///<summary>Signals forced stop to admitted calls and inbox handling attempts.</summary>
      internal CancellationToken ForcedStopToken => _abortDrain.Token;

      ///<summary>How many of its phases have failed so far.</summary>
      internal int FailureCount => _failures.Count;

      ///<summary>Forces the stop, as a cancelled token or a fatal failure does: cancels what its phases can cancel, unless they have ended,<br/>
      /// and begins the final join, which whatever of the stop still runs then has to end in: its phases, or the handover.</summary>
      internal void Force() => _signals.Locked(() =>
      {
         if(!_forced.TrySetResult() || _phasesCompleted) return;
         _cancellationCallbacks = _abortDrain.CancelAsync();
      });

      ///<summary>Starts the stop, and leaves it running, in a scope of its own with no transaction: the stop outlives whatever<br/>
      /// <see cref="System.Transactions.TransactionScope"/> its starter runs in, which would otherwise stay its ambient one after it<br/>
      /// completed, so that reading <see cref="System.Transactions.Transaction.Current"/> anywhere in the stop would throw.</summary>
      internal void Start() => _ = TransactionScopeBX.SuppressAmbientAsync(FinishAsync);

      ///<summary>Records the start of <paramref name="description"/> for timeout diagnostics.</summary>
      internal void ReportPhase(string description) => _timeline.RecordPhaseStart(description);

      ///<summary>Runs a stop phase. A failure forces the stop and is reported after all phases have run.</summary>
      internal async Task RunPhaseAsync(string description, Func<Task> phase)
      {
         _timeline.RecordPhaseStart(description);
         if(!await _failures.RunAsync(phase).caf()) Force();
      }

      ///<summary>Records a failure from work a phase awaited, such as a handover callback. The failure is reported<br/>
      /// with phase failures without forcing the stop.</summary>
      internal void RecordFailureWithoutForcingStop(Exception failure) => _failures.Add(failure);

      async Task FinishAsync()
      {
         var finalJoinTimeout = AwaitFinalJoinTimeoutAsync();
         _ = ForceOnFirstFatalFailureAsync();
         var work = Task.Run(() => TransactionScopeBX.SuppressAmbientAsync(RunPhasesAsync));
         var grace = Task.WhenAny(work, _forced.Task).WaitAsync(GracePeriod, _engine._clock);
         await grace.caf(ConfigureAwaitOptions.SuppressThrowing);

         TimeoutException? timeout = null;
         if(!work.IsCompleted)
         {
            Force();
            await Task.WhenAny(work, finalJoinTimeout).caf();
            if(!work.IsCompleted)
            {
               _engine._endpointLifecycle?.OnFinalJoinTimeout();
               var release = _engine._endpointLifecycle == null ? "" : " If disposal has been requested, the endpoint releases its resources on the thread pool once that work ends.";
               timeout = new TimeoutException($"{_engine.StopTargetDescription} had not stopped {FinalJoinDuration} after forced stop: it is still {_timeline.CurrentPhase}.{release} {_timeline.Describe()}{_engine.ObservationDispatcher.DescribeTheObserversStillObserving()} Thread pool: {ThreadPool.DescribeState()}");
               await FailAttemptAndMonitorRemainingWorkAsync(work, timeout).caf();
            }
         }

         await work.caf(ConfigureAwaitOptions.SuppressThrowing);
         var cancellationCallbacks = _signals.Locked(() =>
         {
            _phasesCompleted = true;
            return _cancellationCallbacks;
         });
         await cancellationCallbacks.caf(ConfigureAwaitOptions.SuppressThrowing);
         _abortDrain.Dispose();

         var failures = new List<Exception>();
         if(timeout != null) failures.Add(timeout);
         if(work.Exception != null) failures.AddRange(work.Exception.InnerExceptions);
         if(work.IsCanceled) failures.Add(new TaskCanceledException(work));
         if(cancellationCallbacks.Exception != null) failures.AddRange(cancellationCallbacks.Exception.InnerExceptions);
         if(Trigger == StopTrigger.Handover && _engine._endpointLifecycle is {} endpointLifecycle) failures.AddRange(await HandOverAsync(endpointLifecycle, finalJoinTimeout).caf());
         _engine.CompleteStopped(failures.Count switch { 0 => null, 1 => failures[0], _ => new AggregateException(failures) });
         if(_engine.StoppingFinished.Exception is {} failure) _attempt.TrySetException(failure.InnerExceptions);
         else _attempt.TrySetResult();
      }

      ///<summary>Hands the endpoint over (<see cref="IEndpointLifecycle.HandOverAsync"/>), once the stop's phases have ended, outside their grace,<br/>
      /// within <see cref="HandoverTimeout"/>, and returns what it failed on. Once the stop is forced, by a cancelled token or a fatal failure,<br/>
      /// before or during the handover, the handover has until <paramref name="finalJoinTimeout"/>, as the phases have. A handover that<br/>
      /// outlives its time fails the stop's attempt at once, as the phases do, and is waited for: <see cref="LocalTessagingEngine.Stopped"/><br/>
      /// reports the timeout once it has ended, or at once with a fatal failure reported meanwhile.</summary>
      async Task<IReadOnlyList<Exception>> HandOverAsync(IEndpointLifecycle endpointLifecycle, Task finalJoinTimeout)
      {
         //On a thread of the pool, so that a disposal that blocks doesn't hold off the budget, and in no transaction, as the phases.
         var handover = Task.Run(() => TransactionScopeBX.SuppressAmbientAsync(() => endpointLifecycle.HandOverAsync(ReportPhase)));
         var handoverWait = Task.WhenAny(handover, finalJoinTimeout).WaitAsync(HandoverTimeout, _engine._clock);
         await handoverWait.caf(ConfigureAwaitOptions.SuppressThrowing);
         List<Exception> failures = [];
         if(!handover.IsCompleted)
         {
            var timeoutDescription = finalJoinTimeout.IsCompleted ? $"when its final join ended, {FinalJoinDuration} after its stop was forced" : $"{HandoverTimeout} after its stop's phases had ended";
            var timeout = new TimeoutException($"{_engine.StopTargetDescription} had not handed itself over {timeoutDescription}: it is still {_timeline.CurrentPhase}, and releases its process lock only once that has ended. {_timeline.Describe()}");
            failures.Add(timeout);
            await FailAttemptAndMonitorRemainingWorkAsync(handover, timeout).caf();
         }

         await handover.caf(ConfigureAwaitOptions.SuppressThrowing);
         if(handover.Exception != null) failures.AddRange(handover.Exception.InnerExceptions);
         return failures;
      }

      ///<summary>Fails the stop's attempt at once with <paramref name="timeout"/>, while <paramref name="work"/>, the part of the stop that<br/>
      /// outlived its time, still runs. Should a fatal failure be reported before that work ends, it faults <see cref="LocalTessagingEngine.Stopped"/><br/>
      /// at once, so that an application that ends its process on it doesn't wait for work that may never end.</summary>
      async Task FailAttemptAndMonitorRemainingWorkAsync(Task work, TimeoutException timeout)
      {
         _engine.Log().Critical(timeout, timeout.Message);
         _attempt.TrySetException(timeout);
         //A fatal failure can also arrive after an ordinary stop has already timed out.
         await Task.WhenAny(work, _engine._fatalFailures.FirstReported).caf();
         if(!work.IsCompleted) _engine.ReportFatalFailureBeforeStopCompletion(_timeline.CurrentPhase, timeout);
      }

      ///<summary>Completes <see cref="FinalJoinDuration"/> after the stop is forced: whatever of the stop still runs then, its phases or the<br/>
      /// handover, has outlived the join, so the attempt of a forced stop fails no later.</summary>
      async Task AwaitFinalJoinTimeoutAsync()
      {
         await _forced.Task.caf();
         await Task.Delay(FinalJoinDuration, _engine._clock).caf();
      }

      ///<summary>Forces the stop on the first fatal failure, whatever of it runs then: the engine's own watch for one, which starts or joins<br/>
      /// the stop forced, ends once the engine is disposed, as the handover's disposal of the endpoint's container disposes it.</summary>
      async Task ForceOnFirstFatalFailureAsync()
      {
         await _engine._fatalFailures.FirstReported.caf();
         Force();
      }

      ///<summary>Runs the engine stop phases, including any surrounding endpoint phases, then reports failures.</summary>
      async Task RunPhasesAsync()
      {
         if(_engine._endpointLifecycle is {} endpointLifecycle) await endpointLifecycle.RunStopPhasesAsync(this, RunEngineStopPhasesAsync).caf();
         else await RunEngineStopPhasesAsync(unitsOfWork => ReportPhase(DescribePendingUnitsOfWork(unitsOfWork))).caf();
         _failures.ThrowIfAny($"{_engine.StopTargetDescription} failed in several phases of its stop.");
      }

      ///<summary>Closes admission, reports pending units of work to <paramref name="reportPendingUnitsOfWork"/>,<br/>
      /// then drains and stops the observers. Only the caller's wait has a timeout.</summary>
      async Task RunEngineStopPhasesAsync(Action<IReadOnlyList<string>> reportPendingUnitsOfWork)
      {
         await RunPhaseAsync("closing it to units of work that would begin publishing or sending", () => _engine.CloseUnitOfWorkAdmissionAsync(reportPendingUnitsOfWork, _stopCallerUnitOfWork)).caf();
         await RunPhaseAsync("draining tevent observers", () => _engine.DrainAndStopObserversAsync(_stopCallerUnitOfWork)).caf();
      }

      static string DescribePendingUnitsOfWork(IReadOnlyList<string> unitsOfWork) =>
         $"waiting for units of work that began publishing through it to end: {string.Join("; ", unitsOfWork)}. The stop rejects any other that "
       + "would begin, and waits for these, so that what they commit is observed. Stop that work, or wait for it to end, before stopping the engine";
   }
}
