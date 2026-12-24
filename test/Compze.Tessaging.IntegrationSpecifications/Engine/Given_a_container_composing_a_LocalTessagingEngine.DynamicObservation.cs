using System.Collections.Concurrent;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.Internals.TransactionsBX.Testing;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Engine;

///<summary>Dynamic observers, created through <see cref="IDynamicTeventObservers"/>: they observe as composed observers do, from<br/>
/// their creation until they are disposed. A plain container has no other endpoints, so nothing is subscribed to for them: they<br/>
/// may observe any tevent type.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   IDynamicTeventObservers DynamicTeventObservers => Container.RootResolver.Resolve<IDynamicTeventObservers>();

   ILocalTessagingEngine Engine => Container.RootResolver.Resolve<ILocalTessagingEngine>();

   void PublishInUnitOfWork(params IEnumerable<ITevent> tevents) =>
      Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var publisher = unitOfWork.Resolve<IUnitOfWorkTeventPublisher>();
         foreach(var tevent in tevents) publisher.Publish(tevent);
      });

   public class with_a_dynamic_observer_of_numbered_tevents : Given_a_container_composing_a_LocalTessagingEngine
   {
      ConcurrentQueue<int> ObservedSequenceNumbers { get; } = [];
      IDisposable Observation { get; }

      protected with_a_dynamic_observer_of_numbered_tevents()
      {
         ComposeContainerWithEngine(_ => {});
         Observation = DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) => ObservedSequenceNumbers.Enqueue(tevent.SequenceNumber)));
      }

      public class after_a_unit_of_work_that_rolls_back_publishes_tevent_1_and_one_that_commits_publishes_tevent_2 : with_a_dynamic_observer_of_numbered_tevents
      {
         public after_a_unit_of_work_that_rolls_back_publishes_tevent_1_and_one_that_commits_publishes_tevent_2()
         {
            Invoking(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
                          {
                             Transaction.Current!.FailOnPrepare();
                             unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyNumberedTevent(1));
                          }))
                         .Must().Throw<TransactionAbortedException>();
            PublishInUnitOfWork(new MyNumberedTevent(2));
         }

         protected override async Task InitializeAsyncInternal() => await Engine.AwaitNoTessagesInFlightAsync();

         [PCT] public void it_observes_only_the_committed_tevent_2() => ObservedSequenceNumbers.Must().SequenceEqual([2]);
      }

      public class after_tevent_1_is_published_then_the_observer_is_disposed_twice_then_tevent_2_is_published : with_a_dynamic_observer_of_numbered_tevents
      {
         public after_tevent_1_is_published_then_the_observer_is_disposed_twice_then_tevent_2_is_published() => PublishInUnitOfWork(new MyNumberedTevent(1));

         protected override async Task InitializeAsyncInternal()
         {
            await Engine.AwaitNoTessagesInFlightAsync();
            Observation.Dispose();
            Observation.Dispose();
            PublishInUnitOfWork(new MyNumberedTevent(2));
            await Engine.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void it_observed_only_tevent_1() => ObservedSequenceNumbers.Must().SequenceEqual([1]);
      }
   }

   public class with_an_async_dynamic_observer_that_awaits_before_recording_each_tevent : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      int[] _observationsAtWaitCompletion = [];

      public with_an_async_dynamic_observer_that_awaits_before_recording_each_tevent()
      {
         ComposeContainerWithEngine(_ => {});
         DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published tevent) =>
         {
            await Task.Delay(TimeSpan.FromMilliseconds(50));
            _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
         }));
         for(var sequenceNumber = 1; sequenceNumber <= 3; sequenceNumber++) PublishInUnitOfWork(new MyNumberedTevent(sequenceNumber));
      }

      protected override async Task InitializeAsyncInternal()
      {
         await Engine.AwaitNoTessagesInFlightAsync();
         _observationsAtWaitCompletion = [.._observedSequenceNumbers];
      }

      [PCT] public void awaiting_no_tessages_in_flight_waits_until_it_has_observed_every_tevent_in_publish_order() =>
         _observationsAtWaitCompletion.Must().SequenceEqual([1, 2, 3]);
   }

   public class with_a_dynamic_observer_that_disposes_its_own_observation_when_it_observes_a_tevent : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      readonly IDisposable? _observation;
      bool _selfDisposalReturned;

      public with_a_dynamic_observer_that_disposes_its_own_observation_when_it_observes_a_tevent()
      {
         ComposeContainerWithEngine(_ => {});
         _observation = DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) =>
         {
            _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
            _observation!.Dispose(); //Assigned before the tevent it observes is published.
            _selfDisposalReturned = true;
         }));
         PublishInUnitOfWork(new MyNumberedTevent(1));
      }

      protected override async Task InitializeAsyncInternal()
      {
         await Engine.AwaitNoTessagesInFlightAsync();
         PublishInUnitOfWork(new MyNumberedTevent(2));
         await Engine.AwaitNoTessagesInFlightAsync();
      }

      [PCT] public void disposing_from_its_own_call_returns() => _selfDisposalReturned.Must().BeTrue();
      [PCT] public void it_observes_nothing_after_it_disposed_itself() => _observedSequenceNumbers.Must().SequenceEqual([1]);
   }

   public class with_a_dynamic_observer_that_disposes_its_own_observation_and_then_waits_at_a_closed_gate_when_it_observes_a_tevent : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly IThreadGate _gateAfterDisposing = IThreadGate.NewClosed(WaitTimeout.Seconds(10), nameof(_gateAfterDisposing));
      readonly IDisposable? _observation;

      protected with_a_dynamic_observer_that_disposes_its_own_observation_and_then_waits_at_a_closed_gate_when_it_observes_a_tevent()
      {
         ComposeContainerWithEngine(_ => {});
         _observation = DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published _) =>
         {
            _observation!.Dispose(); //Assigned before the tevent it observes is published.
            await _gateAfterDisposing.AwaitPassThroughAsync();
         }));
         PublishInUnitOfWork(new MyNumberedTevent(1));
      }

      ///<summary>Starts <paramref name="wait"/> once the observer's call has disposed its observation and waits at the gate, then opens the<br/>
      /// gate and awaits <paramref name="wait"/>. Returns whether <paramref name="wait"/> had completed before the gate opened.</summary>
      protected async Task<bool> HasCompletedBeforeObserverReturnAsync(Func<Task> wait)
      {
         await _gateAfterDisposing.AwaitQueueLengthEqualToAsync(1);
         var waiting = wait();
         var completedBeforeObserverReturn = waiting.IsCompleted;
         _gateAfterDisposing.Open();
         await waiting;
         return completedBeforeObserverReturn;
      }

      public class awaiting_no_tessages_in_flight : with_a_dynamic_observer_that_disposes_its_own_observation_and_then_waits_at_a_closed_gate_when_it_observes_a_tevent
      {
         bool _completedBeforeObserverReturn;

         protected override async Task InitializeAsyncInternal() => _completedBeforeObserverReturn = await HasCompletedBeforeObserverReturnAsync(() => Engine.AwaitNoTessagesInFlightAsync());

         [PCT] public void waits_for_the_call_to_return() => _completedBeforeObserverReturn.Must().BeFalse();
      }

      public class stopping_the_engine : with_a_dynamic_observer_that_disposes_its_own_observation_and_then_waits_at_a_closed_gate_when_it_observes_a_tevent
      {
         bool _completedBeforeObserverReturn;

         protected override async Task InitializeAsyncInternal() => _completedBeforeObserverReturn = await HasCompletedBeforeObserverReturnAsync(() => Engine.StopAsync());

         [PCT] public void waits_for_the_call_to_return() => _completedBeforeObserverReturn.Must().BeFalse();
      }
   }

   public class with_dynamic_observers_of_a_tevents_base_interface_and_of_an_unrelated_interface : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<IMyGreetingTevent.Requested> _baseInterfaceObservations = [];
      readonly ConcurrentQueue<IMyWeatherTevent.Changed> _unrelatedInterfaceObservations = [];
      readonly MySpecialGreetingRequestedTevent _publishedTevent = new();

      public with_dynamic_observers_of_a_tevents_base_interface_and_of_an_unrelated_interface()
      {
         ComposeContainerWithEngine(_ => {});
         DynamicTeventObservers.ObserveTevents(observe => observe
                                            .ForTevent((IMyGreetingTevent.Requested tevent) => _baseInterfaceObservations.Enqueue(tevent))
                                            .ForTevent((IMyWeatherTevent.Changed tevent) => _unrelatedInterfaceObservations.Enqueue(tevent)));
         PublishInUnitOfWork(_publishedTevent);
      }

      protected override async Task InitializeAsyncInternal() => await Engine.AwaitNoTessagesInFlightAsync();

      [PCT] public void the_observer_of_the_base_interface_observes_the_published_tevent() => _baseInterfaceObservations.Single().Must().ReferenceEqual(_publishedTevent);
      [PCT] public void the_observer_of_the_unrelated_interface_observes_nothing() => _unrelatedInterfaceObservations.Must().BeEmpty();
   }

   public class with_a_dynamic_observer_that_throws_when_it_observes_tevent_1 : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];

      public with_a_dynamic_observer_that_throws_when_it_observes_tevent_1()
      {
         ComposeContainerWithEngine(_ => {});
         DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) =>
         {
            if(tevent.SequenceNumber == 1) throw new Exception("thrown by the dynamic observer");
            _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
         }));
         PublishInUnitOfWork(new MyNumberedTevent(1));
         PublishInUnitOfWork(new MyNumberedTevent(2));
      }

      protected override async Task InitializeAsyncInternal() => await Engine.AwaitNoTessagesInFlightAsync();

      [PCT] public void it_still_observes_tevent_2() => _observedSequenceNumbers.Must().SequenceEqual([2]);
   }

   public class with_dynamic_observers_per_unit_of_work_and_per_tevent_and_no_composed_subscriptions : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<IMyGreetingTevent.SpeciallyRequested> _observedTevents = [];
      readonly ConcurrentQueue<IReadOnlyList<IMyGreetingTevent.Requested>> _observedLists = [];
      readonly MySpecialGreetingRequestedTevent _publishedTevent = new();

      public with_dynamic_observers_per_unit_of_work_and_per_tevent_and_no_composed_subscriptions()
      {
         ComposeContainerWithEngine(_ => {});
         DynamicTeventObservers.ObserveTevents(observe => observe
                                            .ForTevent((IMyGreetingTevent.SpeciallyRequested tevent) => _observedTevents.Enqueue(tevent))
                                            .ForTeventsPerUnitOfWork((IReadOnlyList<IMyGreetingTevent.Requested> tevents) => _observedLists.Enqueue(tevents)));
         PublishInUnitOfWork(_publishedTevent);
      }

      protected override async Task InitializeAsyncInternal() => await Engine.AwaitNoTessagesInFlightAsync();

      [PCT] public void the_observer_of_each_tevent_observes_the_published_tevent() => _observedTevents.Single().Must().ReferenceEqual(_publishedTevent);
      [PCT] public void the_per_unit_of_work_observer_observes_it_in_a_list_of_its_own() => _observedLists.Single().Single().Must().ReferenceEqual(_publishedTevent);
   }

   public class after_stopping_the_engine : Given_a_container_composing_a_LocalTessagingEngine
   {
      public after_stopping_the_engine() => ComposeContainerWithEngine(_ => {});

      protected override async Task InitializeAsyncInternal() => await Engine.StopAsync();

      [PCT] public void creating_a_dynamic_observer_throws_stating_that_the_engine_has_stopped() =>
         Invoking(() => DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published _) => {})))
            .Must().Throw<Exception>()
            .Which.Message.Must().Contain("has stopped");
   }
}
