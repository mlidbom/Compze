using Compze.Internals.Logging;
using System.Runtime.ExceptionServices;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.DependencyInjection;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Engine._private;
using Compze.Threading.Tasks;
using Compze.Internals.SystemCE.ThreadingCE;
using Compze.Threading;

namespace Compze.Tessaging.Endpoints;

public abstract partial class Endpoint
{
   ///<summary>What started an endpoint's one stop, which decides what reports the failure the stop ends on.</summary>
   enum StopStarter
   {
      ///<summary>A call of <see cref="Endpoint.StopAsync"/>, which throws what the stop fails on: the owner's call, or one of the<br/>
      /// endpoint's start or of its host's.</summary>
      ACallOfStopAsync,

      ///<summary>The endpoint's disposal, its own or its host's, which throws what the stop fails on.</summary>
      Disposal,

      ///<summary>A fatal failure of the endpoint's own machinery: no call reports what the stop fails on, only<br/>
      /// <see cref="Endpoint.Stopped"/> does.</summary>
      ItsOwnFatalFailure
   }

   ///<summary>Owns one stop through actual quiescence. Its caller can learn that the bounded join expired while<br/>
   /// the stopping phases still own the endpoint's resources and process lock.</summary>
#pragma warning disable CA1001 // FinishAsync disposes the stop source only after its work and cancellation callbacks finish.
   sealed class Stopping(Endpoint endpoint, StopStarter startedBy)
   {
#pragma warning restore CA1001
      static readonly TimeSpan Grace = TimeSpan.FromSeconds(30);
      static readonly TimeSpan FinalJoin = TimeSpan.FromSeconds(5);
      readonly Endpoint _endpoint = endpoint;
      internal StopStarter StartedBy { get; } = startedBy;
      readonly IMonitor _signals = IMonitor.New();
      readonly CancellationTokenSource _abortDrain = new();
      readonly TaskCompletionSource _forced = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly TaskCompletionSource _attempt = new(TaskCreationOptions.RunContinuationsAsynchronously);
      Task _notifying = Task.CompletedTask;
      bool _finished;
      readonly StopTimeline _timeline = new("waiting for its stopping work to start");
      //A retry gets the final outcome once both the public report and the independent writer joins are complete.
      internal Task Attempt => _endpoint.Stopped.IsCompleted && _endpoint.StoppingFinished.IsCompleted ? _endpoint.StoppingFinished : _attempt.Task;
      internal bool WaitingAfterTimeout => _attempt.Task.IsCompleted && !_endpoint.StoppingFinished.IsCompleted;

      internal void Force() => _signals.Locked(() =>
      {
         if(_finished || !_forced.TrySetResult()) return;
         _notifying = _abortDrain.CancelAsync();
      });

      internal void Start() => _ = FinishAsync();

      ///<summary>The endpoint, as the refusals of what comes after its stop name it.</summary>
      string WhatItsStopStops => $"Endpoint '{_endpoint._configuration.Name}' ({_endpoint.Id})";

      async Task FinishAsync()
      {
         var work = Task.Run(() => TransactionScopeCe.SuppressAmbientAsync(RunPhasesAsync));
         var grace = Task.WhenAny(work, _forced.Task).WaitAsync(Grace);
         await ((Task)grace).caf(ConfigureAwaitOptions.SuppressThrowing);

         TimeoutException? timeout = null;
         if(!work.IsCompleted)
         {
            Force();
            await work.WaitAsync(FinalJoin).caf(ConfigureAwaitOptions.SuppressThrowing);
            if(!work.IsCompleted)
            {
               _endpoint._requestHandlers.CloseLoopbackAdmission();
               timeout = new TimeoutException($"Endpoint '{_endpoint._configuration.Name}' had not stopped {FinalJoin} after forced stop: it is still {_timeline.CurrentPhase}. It retains its resources until that work ends. {_timeline.Describe()} Thread pool: {ThreadPoolCE.DescribeState()}");
               _endpoint.Log().Critical(timeout, timeout.Message);
               _attempt.TrySetException(timeout);
               //A fatal failure can also arrive after an ordinary stop has already timed out.
               await Task.WhenAny(work, _endpoint._fatalFailures.FirstReported).caf();
               if(!work.IsCompleted) _endpoint.ReportFatalFailureWithWorkStillRunning(_timeline.CurrentPhase, timeout);
            }
         }

         await work.caf(ConfigureAwaitOptions.SuppressThrowing);
         var notifying = _signals.Locked(() =>
         {
            _finished = true;
            return _notifying;
         });
         await notifying.caf(ConfigureAwaitOptions.SuppressThrowing);
         _abortDrain.Dispose();

         var failures = new List<Exception>();
         if(timeout != null) failures.Add(timeout);
         if(work.Exception != null) failures.AddRange(work.Exception.InnerExceptions);
         if(work.IsCanceled) failures.Add(new TaskCanceledException(work));
         if(notifying.Exception != null) failures.AddRange(notifying.Exception.InnerExceptions);
         _endpoint.CompleteStopped(failures.Count switch { 0 => null, 1 => failures[0], _ => new AggregateException(failures) });
         if(_endpoint.StoppingFinished.Exception is {} failure) _attempt.TrySetException(failure.InnerExceptions);
         else _attempt.TrySetResult();
      }

      async Task RunPhasesAsync()
      {
         var failures = new List<Exception>();
         _timeline.Began("registering cancellation for admitted calls and inbox handlers");
         var handlers = _endpoint._requestHandlers;
         Task signallingCalls = Task.CompletedTask;
         var calls = _abortDrain.Token.Register(() => signallingCalls = handlers.CancelAdmittedCallsAsync());
         var inbox = _endpoint.StopHandlingInTheInboxWhenCancelled(_abortDrain.Token);
         await PhaseAsync("interrupting startup", _endpoint._stopStarting.CancelAsync).caf();
         //An earlier start still owns every resource it acquired. Even if the bounded attempt times out,
         //only that start leaving the gate permits teardown to touch those resources.
         _timeline.Began("waiting for startup");
         await _endpoint._lifecycleGate.WaitAsync().caf();
         _endpoint._lifecycleGate.Release();
         await PhaseAsync("retracting its address", () => _endpoint.RetractAddressAsync(ReportStopPhase)).caf();
         //An announcement failure is reported but says nothing about the lifetime of a writer.
         var failuresBeforeJoining = failures.Count;
         try
         {
            await PhaseAsync("dropping the best-effort tevents waiting for a publisher's handover", () =>
            {
               _endpoint.ServiceLocator.Resolve<Compze.Tessaging.TessageBus._private.BestEffortDelivery.DeliveringPublisherInstances>().Stop();
               return Task.CompletedTask;
            }).caf();
            await PhaseAsync("stopping subscription notification handlers", () => _endpoint.ServiceLocator.Resolve<Compze.Tessaging.TessageBus._private.BestEffortDelivery.SubscriptionNotificationHandlers>().StopAsync()).caf();
            await PhaseAsync("draining admitted remote executions", handlers.AwaitRemoteExecutionsAsync).caf();
            await PhaseAsync("stopping outgoing delivery streams", () => _endpoint.StopSendingAsync(ReportStopPhase)).caf();
            await PhaseAsync("stopping its transport", _endpoint.StopListeningAsync).caf();
            await PhaseAsync("draining its inbox", () => _endpoint.DrainTheInboxAsync(_abortDrain.Token)).caf();
            await PhaseAsync("draining administration tevents", () => _endpoint.ServiceLocator.Resolve<AdministrationTeventDispatcher>().StopAsync()).caf();
            await PhaseAsync("closing it to units of work that would begin publishing or sending", () => _endpoint.ServiceLocator.Resolve<AdmissionOfUnitsOfWork>().CloseAsync(WhatItsStopStops, unitsOfWork => ReportStopPhase(WaitingForTheUnitsOfWorkAdmitted(unitsOfWork)), CancellationToken.None)).caf();
            await PhaseAsync("draining tevent observers", () => _endpoint.ServiceLocator.Resolve<TeventObservationDispatcher>().StopAsync(WhatItsStopStops, WaitTimeout.Infinite, CancellationToken.None)).caf();
         }
         finally
         {
            await PhaseAsync("draining admitted loopback executions", handlers.CloseLoopbackAndDrainAsync).caf();
            _timeline.Began("unregistering cancellation for admitted calls");
            await calls.DisposeAsync().caf();
            _timeline.Began("unregistering cancellation for inbox handlers");
            await inbox.DisposeAsync().caf();
            await PhaseAsync("joining cancellation callbacks", () => signallingCalls).caf();
         }
         await PhaseAsync("joining durable admissions and settling process ownership", () => _endpoint.FinishProcessOwnershipAsync(failures.Count == failuresBeforeJoining, ReportStopPhase)).caf();
         if(failures.Count == 1) ExceptionDispatchInfo.Throw(failures[0]);
         if(failures.Count != 0) throw new AggregateException(failures);

         void ReportStopPhase(string description) => _timeline.Began(description);

         static string WaitingForTheUnitsOfWorkAdmitted(IReadOnlyList<string> unitsOfWork) =>
            $"waiting for units of work that began publishing or sending through it to end: {string.Join("; ", unitsOfWork)}. The stop refuses any "
          + "other that would begin, and waits for these, so that what they commit is observed, and written before it gives up its process lock, "
          + $"such as units of work that the application runs itself through {nameof(Typermedia.IIndependentLocalTypermediaNavigator)}. "
          + "Stop that work, or wait for it to end, before stopping the endpoint";

         async Task PhaseAsync(string description, Func<Task> phase)
         {
            _timeline.Began(description);
            try { await phase().caf(); }
#pragma warning disable CA1031 // Continue the remaining drains and surface every phase failure through Stopped.
            catch(Exception failure)
#pragma warning restore CA1031
            {
               failures.Add(failure);
               Force();
            }
         }
      }
   }
}
