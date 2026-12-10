using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>Ending dynamic observers with <see cref="IDynamicTeventObservation.EndAsync"/>, which, unlike disposing, waits for their<br/>
/// call under way: so an observer whose call publishes can be ended, and the engine then stopped.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public class with_a_dynamic_observer_of_numbered_tevents_that_waits_at_a_closed_gate_and_then_publishes_tevent_3_when_it_observes_tevent_1 : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly IThreadGate _gateInTheCall = IThreadGate.NewClosed(WaitTimeout.Seconds(10), nameof(_gateInTheCall));
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      readonly ConcurrentQueue<int> _handledSequenceNumbers = [];
      readonly IDynamicTeventObservation _observation;

      protected with_a_dynamic_observer_of_numbered_tevents_that_waits_at_a_closed_gate_and_then_publishes_tevent_3_when_it_observes_tevent_1()
      {
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
            .ForTevent((IMyNumberTevent.Published tevent) => _handledSequenceNumbers.Enqueue(tevent.SequenceNumber))));
         _observation = DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published tevent) =>
         {
            _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
            if(tevent.SequenceNumber != 1) return;
            await _gateInTheCall.AwaitPassThroughAsync();
            await Container.RootResolver.Resolve<IIndependentTeventPublisher>().PublishAsync(new MyNumberedTevent(3));
         }));
         PublishInAUnitOfWork(new MyNumberedTevent(1));
      }

      Task TheCallWaitsAtTheGateAsync() => _gateInTheCall.AwaitQueueLengthEqualToAsync(1);

      public class ending_it_with_EndAsync_then_publishing_tevent_2_then_letting_the_call_go_on : with_a_dynamic_observer_of_numbered_tevents_that_waits_at_a_closed_gate_and_then_publishes_tevent_3_when_it_observes_tevent_1
      {
         bool _theEndHadCompletedBeforeTheCallWentOn;
         TaskStatus _statusOfASecondEndOnceItReturned;
         Task _theEnginesStopAfterwards = Task.CompletedTask;

         protected override async Task InitializeAsyncInternal()
         {
            await TheCallWaitsAtTheGateAsync();
            var ending = _observation.EndAsync();
            _theEndHadCompletedBeforeTheCallWentOn = ending.IsCompleted;
            PublishInAUnitOfWork(new MyNumberedTevent(2));
            _gateInTheCall.Open();
            await ending;
            _statusOfASecondEndOnceItReturned = _observation.EndAsync().Status;
            await Task.WhenAny(_theEnginesStopAfterwards = Engine.StopAsync());
         }

         [PCT] public void the_end_completes_only_once_the_call_has_returned() => _theEndHadCompletedBeforeTheCallWentOn.Must().BeFalse();
         [PCT] public void it_observes_nothing_published_after_it_was_ended() => _observedSequenceNumbers.Must().SequenceEqual([1]);
         [PCT] public void the_tevent_3_its_call_published_after_the_end_began_is_handled() => _handledSequenceNumbers.Must().SequenceEqual([1, 2, 3]);
         [PCT] public void a_second_end_has_completed_when_EndAsync_returns() => _statusOfASecondEndOnceItReturned.Must().Be(TaskStatus.RanToCompletion);
         [PCT] public void the_engine_then_stops_without_failing() => _theEnginesStopAfterwards.Status.Must().Be(TaskStatus.RanToCompletion);
      }

      public class ending_it_with_EndAsync_and_cancelling_the_wait_then_publishing_tevent_2_then_letting_the_call_go_on : with_a_dynamic_observer_of_numbered_tevents_that_waits_at_a_closed_gate_and_then_publishes_tevent_3_when_it_observes_tevent_1
      {
         TaskStatus _statusOfTheEndWhileTheCallWaited;

         protected override async Task InitializeAsyncInternal()
         {
            await TheCallWaitsAtTheGateAsync();
            _statusOfTheEndWhileTheCallWaited = await StatusOfAnEndWhoseWaitIsCancelledAtOnceAsync();
            PublishInAUnitOfWork(new MyNumberedTevent(2));
            _gateInTheCall.Open();
            await Engine.AwaitNoTessagesInFlightAsync();
         }

         async Task<TaskStatus> StatusOfAnEndWhoseWaitIsCancelledAtOnceAsync()
         {
            using var cancellation = new CancellationTokenSource();
            var ending = _observation.EndAsync(cancellation.Token);
            await cancellation.CancelAsync();
            await Task.WhenAny(ending);
            return ending.Status;
         }

         [PCT] public void the_end_is_cancelled_while_the_call_is_still_under_way() => _statusOfTheEndWhileTheCallWaited.Must().Be(TaskStatus.Canceled);
         [PCT] public void it_observes_nothing_published_after_it_was_ended() => _observedSequenceNumbers.Must().SequenceEqual([1]);
      }

      public class ending_it_with_EndAsync_and_blocking_on_its_task_on_a_thread_of_its_own_then_letting_the_call_go_on : with_a_dynamic_observer_of_numbered_tevents_that_waits_at_a_closed_gate_and_then_publishes_tevent_3_when_it_observes_tevent_1
      {
         bool _theBlockedEndReturned;

         protected override async Task InitializeAsyncInternal()
         {
            await TheCallWaitsAtTheGateAsync();
            var ending = _observation.EndAsync();
#pragma warning disable VSTHRD002 // Blocking on the end's task is what this specifies: a caller may, such as in a synchronous callback.
            var blockingOnTheEnd = new Thread(() => ending.GetAwaiter().GetResult());
#pragma warning restore VSTHRD002
            blockingOnTheEnd.Start();
            _gateInTheCall.Open();
            _theBlockedEndReturned = blockingOnTheEnd.Join(TimeSpan.FromSeconds(10));
            await Engine.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void the_blocked_end_returns() => _theBlockedEndReturned.Must().BeTrue();
      }
   }

   public class with_a_dynamic_observer_of_numbered_tevents_that_ends_its_own_observation_with_EndAsync_when_it_observes_tevent_1 : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      readonly IDynamicTeventObservation? _observation;
      string? _messageOfWhatEndingFromItsOwnCallThrew;

      public with_a_dynamic_observer_of_numbered_tevents_that_ends_its_own_observation_with_EndAsync_when_it_observes_tevent_1()
      {
         ComposeContainerWithEngine(_ => {});
         _observation = DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) =>
         {
            _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
            if(tevent.SequenceNumber != 1) return;
            try
            {
               _ = _observation!.EndAsync(); //Assigned before the tevent it observes is published.
            }
            catch(InvalidOperationException exception)
            {
               _messageOfWhatEndingFromItsOwnCallThrew = exception.Message;
            }
         }));
         PublishInAUnitOfWork(new MyNumberedTevent(1));
      }

      protected override async Task InitializeAsyncInternal()
      {
         await Engine.AwaitNoTessagesInFlightAsync();
         PublishInAUnitOfWork(new MyNumberedTevent(2));
         await Engine.AwaitNoTessagesInFlightAsync();
      }

      [PCT] public void EndAsync_throws_an_InvalidOperationException_saying_it_would_wait_for_itself() => _messageOfWhatEndingFromItsOwnCallThrew.Must().Contain("wait for itself");
      [PCT] public void it_goes_on_observing() => _observedSequenceNumbers.Must().SequenceEqual([1, 2]);
   }
}
