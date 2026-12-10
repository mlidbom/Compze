using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The caller's token ends a wait for the engine's observers (<see cref="ILocalTessagingEngine.AwaitNoTessagesInFlightAsync"/>)<br/>
/// without ending what the observers do: an observer goes on with the components of its scope, and a later wait waits for it.<br/>
/// It forces a stop (<see cref="ILocalTessagingEngine.StopAsync"/>), which goes on: the engine has stopped once the observer has.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public abstract class with_an_observer_held_while_observing_the_first_of_its_tevents : Given_a_container_composing_a_LocalTessagingEngine
   {
      static readonly TimeSpan Promptly = TimeSpan.FromSeconds(10);
      readonly IThreadGate _observerGate = IThreadGate.NewClosed(WaitTimeout.Seconds(10), nameof(_observerGate));
      protected ConcurrentQueue<string> WhatTheObserverDidWithAComponentOfItsScope { get; } = [];

      protected with_an_observer_held_while_observing_the_first_of_its_tevents() =>
         ComposeContainerWithEngine(components => components.Register(Scoped.For<ComponentOfTheObserversScope>().CreatedBy(() => new ComponentOfTheObserversScope())),
                                    engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published tevent, IScopeResolver scope) =>
                                    {
                                       await _observerGate.AwaitPassThroughAsync();
                                       WhatTheObserverDidWithAComponentOfItsScope.Enqueue(scope.Resolve<ComponentOfTheObserversScope>().Describe(tevent));
                                    })));

      ///<summary>Publishes the first tevent, and returns once the observer is held observing it.</summary>
      protected async Task PublishTheFirstTeventAndAwaitTheObserverHeldAsync()
      {
         PublishInAUnitOfWork(new MyNumberedTevent(1));
         await _observerGate.AwaitQueueLengthEqualToAsync(1);
      }

      ///<summary>Cancels a wait the moment it has begun, and returns its status once it has ended, or <see cref="Promptly"/> later.</summary>
      protected static async Task<TaskStatus> StatusOfAWaitCancelledAsItBeginsAsync(Func<CancellationToken, Task> wait)
      {
         using var cancellation = new CancellationTokenSource();
         var waiting = wait(cancellation.Token);
         await cancellation.CancelAsync();
         //Its status shows a wait still running as well as one that ended.
         try { await waiting.WaitAsync(Promptly); }
         catch(Exception exception) when(exception is OperationCanceledException or TimeoutException) {}
         return waiting.Status;
      }

      protected void ReleaseTheObserver() => _observerGate.Open();

      sealed class ComponentOfTheObserversScope
      {
         internal string Describe(IMyNumberTevent.Published tevent) => $"observed {tevent.SequenceNumber}";
      }
   }

   public class after_cancelling_a_wait_for_no_tessages_in_flight_while_the_observer_is_held : with_an_observer_held_while_observing_the_first_of_its_tevents
   {
      TaskStatus _cancelledWait;
      string[] _doneWhenALaterWaitCompleted = [];

      protected override async Task InitializeAsyncInternal()
      {
         await PublishTheFirstTeventAndAwaitTheObserverHeldAsync();
         _cancelledWait = await StatusOfAWaitCancelledAsItBeginsAsync(Engine.AwaitNoTessagesInFlightAsync);
         ReleaseTheObserver();
         await Engine.AwaitNoTessagesInFlightAsync();
         _doneWhenALaterWaitCompleted = [..WhatTheObserverDidWithAComponentOfItsScope];
      }

      [PCT] public void the_wait_ends_cancelled_while_the_observer_is_still_held() => _cancelledWait.Must().Be(TaskStatus.Canceled);

      [PCT] public void the_observer_goes_on_with_a_component_of_its_scope_and_a_later_wait_completes_once_it_has() =>
         _doneWhenALaterWaitCompleted.Must().SequenceEqual(["observed 1"]);
   }

   public class after_cancelling_a_stop_of_the_engine_while_the_observer_is_held : with_an_observer_held_while_observing_the_first_of_its_tevents
   {
      string _whatTheCancelledStopThrew = "";
      bool _theEngineHadStoppedWhileTheObserverWasHeld;
      InvalidOperationException? _refusalOfAPublishOnceTheStopHadBegun;
      string[] _doneWhenTheEngineHadStopped = [];
      TimeoutException? _whatStoppedFaultedWith;
      TimeoutException? _whatTheCancelledStopThrewItself;

      protected override async Task InitializeAsyncInternal()
      {
         await PublishTheFirstTeventAndAwaitTheObserverHeldAsync();
         using var cancellation = new CancellationTokenSource();
         var stopping = Engine.StopAsync(cancellation.Token);
         await cancellation.CancelAsync();
         try { await stopping; }
         catch(TimeoutException timeout)
         {
            _whatTheCancelledStopThrewItself = timeout;
            _whatTheCancelledStopThrew = timeout.Message;
         }
         _theEngineHadStoppedWhileTheObserverWasHeld = Engine.Stopped.IsCompleted;

         try { PublishInAUnitOfWork(new MyNumberedTevent(2)); }
         catch(InvalidOperationException refusal) { _refusalOfAPublishOnceTheStopHadBegun = refusal; }

         ReleaseTheObserver();
         try { await Engine.Stopped; }
         catch(TimeoutException timeout) { _whatStoppedFaultedWith = timeout; }
         _doneWhenTheEngineHadStopped = [..WhatTheObserverDidWithAComponentOfItsScope];
      }

      [PCT] public void the_stop_throws_a_timeout_five_seconds_after_the_cancellation_naming_the_observer_it_still_waits_for() =>
         _whatTheCancelledStopThrew.Must().Contain("after forced stop").Contain($"the observer of {typeof(IMyNumberTevent.Published).FullName}");

      [PCT] public void the_engine_has_not_stopped_while_the_observer_is_held() => _theEngineHadStoppedWhileTheObserverWasHeld.Must().BeFalse();

      [PCT] public void a_unit_of_work_that_would_begin_publishing_once_the_stop_has_begun_is_refused() =>
         _refusalOfAPublishOnceTheStopHadBegun.Must().NotBeNull().Actual.Message.Must().Contain("has stopped, or is stopping");

      [PCT] public void the_engine_has_stopped_once_the_observer_has_observed_the_tevent_committed_before_the_stop() =>
         _doneWhenTheEngineHadStopped.Must().SequenceEqual(["observed 1"]);

      [PCT] public void its_Stopped_task_then_faults_with_the_timeout_the_stop_threw() => _whatStoppedFaultedWith.Must().Be(_whatTheCancelledStopThrewItself);
   }
}
