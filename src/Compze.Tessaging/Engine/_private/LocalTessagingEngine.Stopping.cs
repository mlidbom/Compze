using Compze.Internals.Logging;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

sealed partial class LocalTessagingEngine
{
   ///<summary>What started the engine's one stop, which decides what reports the failure the stop ends on.</summary>
   internal enum StopStarter
   {
      ///<summary>A call of the stop, which throws what the stop fails on: the owner's call, or one of an endpoint's start or of its<br/>
      /// host's.</summary>
      ACallOfStopAsync,

      ///<summary>A disposal, an endpoint's own or its host's, which throws what the stop fails on.</summary>
      Disposal,

      ///<summary>A fatal failure of the engine's own machinery, or of its wire's: no call reports what the stop fails on, only<br/>
      /// <see cref="LocalTessagingEngine.Stopped"/> does.</summary>
      ItsOwnFatalFailure,

      ///<summary>Another process asking for the endpoint the engine is the engine of, which hands itself over to that process: once its<br/>
      /// stop's phases have ended, it disposes the endpoint's container, then releases the endpoint's process lock, outside the phases'<br/>
      /// grace, within a budget of its own (<see cref="Stopping.HandOverBudget"/>), or the final join once the stop is forced. No call<br/>
      /// reports what the stop fails on, only <see cref="LocalTessagingEngine.Stopped"/> does.</summary>
      AHandOver
   }

   ///<summary>Owns one stop through actual quiescence: it runs the stop's phases, the wire's around the engine's own, gives them their<br/>
   /// grace, forces them once the grace ends, and joins them for a while after. Its caller can learn that the join expired while the<br/>
   /// stopping phases still own the engine's resources and, in an exactly-once endpoint, its process lock. A stop that hands the endpoint<br/>
   /// over then runs the hand-over, which a forced stop joins as it joins the phases. The grace, the final join and the hand-over's budget<br/>
   /// pass on the engine's clock (<see cref="LocalTessagingEngine._clock"/>).</summary>
#pragma warning disable CA1001 // FinishAsync disposes the stop source only after its work and cancellation callbacks finish.
   internal sealed class Stopping
   {
#pragma warning restore CA1001
      static readonly TimeSpan Grace = TimeSpan.FromSeconds(30);
      static readonly TimeSpan FinalJoin = TimeSpan.FromSeconds(5);

      ///<summary>How long a stop that hands the endpoint over gives the hand-over, once its phases have ended: the disposal of the endpoint's<br/>
      /// container, which waits for writes still under way, such as a memory image state store's, then the release of its process lock.<br/>
      /// Apart from the phases' grace, so that a hand-over whose disposal is slow but succeeds reports no failure. A forced stop gives it<br/>
      /// no more than its final join.</summary>
      internal static readonly TimeSpan HandOverBudget = TimeSpan.FromMinutes(2);
      readonly LocalTessagingEngine _engine;
      readonly IMonitor _signals = IMonitor.New();
      readonly CancellationTokenSource _abortDrain = new();
      readonly TaskCompletionSource _forced = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly TaskCompletionSource _attempt = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly FailureGatherer _failures = new();
      Task _notifying = Task.CompletedTask;
      bool _thePhasesHaveEnded;
      readonly StopTimeline _timeline = new("waiting for its stopping work to start");
      readonly UnitOfWorkId? _theUnitOfWorkTheStopRunsIn;

      ///<summary>The one stop of <paramref name="engine"/>, which <paramref name="startedBy"/> started, and which doesn't wait for<br/>
      /// <paramref name="theUnitOfWorkTheStopRunsIn"/>, if any, since that can end only after the stop has.</summary>
      internal Stopping(LocalTessagingEngine engine, StopStarter startedBy, UnitOfWorkId? theUnitOfWorkTheStopRunsIn)
      {
         _engine = engine;
         StartedBy = startedBy;
         _theUnitOfWorkTheStopRunsIn = theUnitOfWorkTheStopRunsIn;
      }

      internal StopStarter StartedBy { get; }

      //A retry gets the final outcome once both the public report and the independent writer joins are complete.
      internal Task Attempt => _engine.Stopped.IsCompleted && _engine.StoppingFinished.IsCompleted ? _engine.StoppingFinished : _attempt.Task;
      internal bool WaitingAfterTimeout => _attempt.Task.IsCompleted && !_engine.StoppingFinished.IsCompleted;

      ///<summary>Cancelled when the stop is forced: a phase hands it to the work it can cancel, such as an endpoint's admitted calls<br/>
      /// and inbox tries.</summary>
      internal CancellationToken CancelledWhenForced => _abortDrain.Token;

      ///<summary>How many of its phases have failed so far.</summary>
      internal int FailuresSoFar => _failures.Count;

      ///<summary>Forces the stop, as a cancelled token or a fatal failure does: cancels what its phases can cancel, unless they have ended,<br/>
      /// and begins the final join, which whatever of the stop still runs then has to end in: its phases, or the hand-over.</summary>
      internal void Force() => _signals.Locked(() =>
      {
         if(!_forced.TrySetResult() || _thePhasesHaveEnded) return;
         _notifying = _abortDrain.CancelAsync();
      });

      ///<summary>Starts the stop, and leaves it running, in a scope of its own with no transaction: the stop outlives whatever<br/>
      /// <see cref="System.Transactions.TransactionScope"/> its starter runs in, which would otherwise stay its ambient one after it<br/>
      /// completed, so that reading <see cref="System.Transactions.Transaction.Current"/> anywhere in the stop would throw.</summary>
      internal void Start() => _ = TransactionScopeBX.SuppressAmbientAsync(FinishAsync);

      ///<summary>Tells the stop's timeline that the phase <paramref name="description"/> began, for what a stop that overruns tells of<br/>
      /// where its time went.</summary>
      internal void ReportPhase(string description) => _timeline.Began(description);

      ///<summary>Runs the phase <paramref name="description"/>: a failure of it is kept, to be thrown once every phase has run, and forces<br/>
      /// the stop, so that the remaining phases don't wait out the grace.</summary>
      internal async Task PhaseAsync(string description, Func<Task> phase)
      {
         _timeline.Began(description);
         if(!await _failures.RunAsync(phase).caf()) Force();
      }

      ///<summary>Keeps <paramref name="failure"/>, of work a phase waited for rather than of the phase itself, such as the work an endpoint<br/>
      /// runs when asked to hand over: it is thrown with the phases' failures once every phase has run, and, unlike theirs, doesn't force the<br/>
      /// stop, which goes on as it would have. Called by a phase, as it runs.</summary>
      internal void KeepWithoutForcing(Exception failure) => _failures.Add(failure);

      async Task FinishAsync()
      {
         var theFinalJoinEnds = TheEndOfTheFinalJoinAsync();
         _ = ForceOnTheFirstFatalFailureAsync();
         var work = Task.Run(() => TransactionScopeBX.SuppressAmbientAsync(RunPhasesAsync));
         var grace = Task.WhenAny(work, _forced.Task).WaitAsync(Grace, _engine._clock);
         await grace.caf(ConfigureAwaitOptions.SuppressThrowing);

         TimeoutException? timeout = null;
         if(!work.IsCompleted)
         {
            Force();
            await Task.WhenAny(work, theFinalJoinEnds).caf();
            if(!work.IsCompleted)
            {
               _engine._wire?.OnTheFinalJoinExpired();
               var release = _engine._wire == null ? "" : " If disposal has been requested, the endpoint releases its resources on the thread pool once that work ends.";
               timeout = new TimeoutException($"{_engine.WhatItsStopStops} had not stopped {FinalJoin} after forced stop: it is still {_timeline.CurrentPhase}.{release} {_timeline.Describe()}{_engine.ObservationDispatcher.DescribeTheObserversStillObserving()} Thread pool: {ThreadPool.DescribeState()}");
               await FailTheAttemptWhileItRunsAsync(work, timeout).caf();
            }
         }

         await work.caf(ConfigureAwaitOptions.SuppressThrowing);
         var notifying = _signals.Locked(() =>
         {
            _thePhasesHaveEnded = true;
            return _notifying;
         });
         await notifying.caf(ConfigureAwaitOptions.SuppressThrowing);
         _abortDrain.Dispose();

         var failures = new List<Exception>();
         if(timeout != null) failures.Add(timeout);
         if(work.Exception != null) failures.AddRange(work.Exception.InnerExceptions);
         if(work.IsCanceled) failures.Add(new TaskCanceledException(work));
         if(notifying.Exception != null) failures.AddRange(notifying.Exception.InnerExceptions);
         if(StartedBy == StopStarter.AHandOver && _engine._wire is {} wire) failures.AddRange(await HandOverAsync(wire, theFinalJoinEnds).caf());
         _engine.CompleteStopped(failures.Count switch { 0 => null, 1 => failures[0], _ => new AggregateException(failures) });
         if(_engine.StoppingFinished.Exception is {} failure) _attempt.TrySetException(failure.InnerExceptions);
         else _attempt.TrySetResult();
      }

      ///<summary>Hands the endpoint over (<see cref="IWireOfTheEngine.HandOverAsync"/>), once the stop's phases have ended, outside their grace,<br/>
      /// within <see cref="HandOverBudget"/>, and returns what it failed on. Once the stop is forced, by a cancelled token or a fatal failure,<br/>
      /// before or during the hand-over, the hand-over has until <paramref name="theFinalJoinEnds"/>, as the phases have. A hand-over that<br/>
      /// outlives its time fails the stop's attempt at once, as the phases do, and is waited for: <see cref="LocalTessagingEngine.Stopped"/><br/>
      /// reports the timeout once it has ended, or at once with a fatal failure reported meanwhile.</summary>
      async Task<IReadOnlyList<Exception>> HandOverAsync(IWireOfTheEngine wire, Task theFinalJoinEnds)
      {
         //On a thread of the pool, so that a disposal that blocks doesn't hold off the budget, and in no transaction, as the phases.
         var handingOver = Task.Run(() => TransactionScopeBX.SuppressAmbientAsync(() => wire.HandOverAsync(ReportPhase)));
         var withinItsTime = Task.WhenAny(handingOver, theFinalJoinEnds).WaitAsync(HandOverBudget, _engine._clock);
         await withinItsTime.caf(ConfigureAwaitOptions.SuppressThrowing);
         List<Exception> failures = [];
         if(!handingOver.IsCompleted)
         {
            var outlived = theFinalJoinEnds.IsCompleted ? $"when its final join ended, {FinalJoin} after its stop was forced" : $"{HandOverBudget} after its stop's phases had ended";
            var timeout = new TimeoutException($"{_engine.WhatItsStopStops} had not handed itself over {outlived}: it is still {_timeline.CurrentPhase}, and releases its process lock only once that has ended. {_timeline.Describe()}");
            failures.Add(timeout);
            await FailTheAttemptWhileItRunsAsync(handingOver, timeout).caf();
         }

         await handingOver.caf(ConfigureAwaitOptions.SuppressThrowing);
         if(handingOver.Exception != null) failures.AddRange(handingOver.Exception.InnerExceptions);
         return failures;
      }

      ///<summary>Fails the stop's attempt at once with <paramref name="timeout"/>, while <paramref name="work"/>, the part of the stop that<br/>
      /// outlived its time, still runs. Should a fatal failure be reported before that work ends, it faults <see cref="LocalTessagingEngine.Stopped"/><br/>
      /// at once, so that an application that ends its process on it doesn't wait for work that may never end.</summary>
      async Task FailTheAttemptWhileItRunsAsync(Task work, TimeoutException timeout)
      {
         _engine.Log().Critical(timeout, timeout.Message);
         _attempt.TrySetException(timeout);
         //A fatal failure can also arrive after an ordinary stop has already timed out.
         await Task.WhenAny(work, _engine._fatalFailures.FirstReported).caf();
         if(!work.IsCompleted) _engine.ReportFatalFailureWithWorkStillRunning(_timeline.CurrentPhase, timeout);
      }

      ///<summary>Completes <see cref="FinalJoin"/> after the stop is forced: whatever of the stop still runs then, its phases or the<br/>
      /// hand-over, has outlived the join, so the attempt of a forced stop fails no later.</summary>
      async Task TheEndOfTheFinalJoinAsync()
      {
         await _forced.Task.caf();
         await Task.Delay(FinalJoin, _engine._clock).caf();
      }

      ///<summary>Forces the stop on the first fatal failure, whatever of it runs then: the engine's own watch for one, which starts or joins<br/>
      /// the stop forced, ends once the engine is disposed, as the hand-over's disposal of the endpoint's container disposes it.</summary>
      async Task ForceOnTheFirstFatalFailureAsync()
      {
         await _engine._fatalFailures.FirstReported.caf();
         Force();
      }

      ///<summary>Runs the stop's phases: those of the engine's wire, if it has one, with the engine's own among them, else the engine's<br/>
      /// own alone. Then throws what they failed on.</summary>
      async Task RunPhasesAsync()
      {
         if(_engine._wire is {} wire) await wire.RunTheStopsPhasesAsync(this, RunTheEnginesOwnPhasesAsync).caf();
         else await RunTheEnginesOwnPhasesAsync(unitsOfWork => ReportPhase(WaitingForTheUnitsOfWorkAdmitted(unitsOfWork))).caf();
         _failures.ThrowIfAny($"{_engine.WhatItsStopStops} failed in several phases of its stop.");
      }

      ///<summary>The engine's own phases: closing it to units of work, telling <paramref name="reportTheUnitsOfWorkItWaitsFor"/> of those<br/>
      /// it waits for, then draining its observers, however long they take: the stop's grace and join bound what its caller waits.</summary>
      async Task RunTheEnginesOwnPhasesAsync(Action<IReadOnlyList<string>> reportTheUnitsOfWorkItWaitsFor)
      {
         await PhaseAsync("closing it to units of work that would begin publishing or sending", () => _engine.CloseTheAdmissionOfUnitsOfWorkAsync(reportTheUnitsOfWorkItWaitsFor, _theUnitOfWorkTheStopRunsIn)).caf();
         await PhaseAsync("draining tevent observers", () => _engine.DrainTheObserversForGoodAsync(_theUnitOfWorkTheStopRunsIn)).caf();
      }

      static string WaitingForTheUnitsOfWorkAdmitted(IReadOnlyList<string> unitsOfWork) =>
         $"waiting for units of work that began publishing through it to end: {string.Join("; ", unitsOfWork)}. The stop refuses any other that "
       + "would begin, and waits for these, so that what they commit is observed. Stop that work, or wait for it to end, before stopping the engine";
   }
}
