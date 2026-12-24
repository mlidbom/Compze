using System.Collections.Concurrent;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.InProcess;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Engine;

///<summary>Observers of each committed unit of work's tevents as one list, declared with <c>ForTeventsPerUnitOfWork</c>: composed<br/>
/// observers and dynamic observers.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public class with_a_composed_observer_of_numbered_tevents_per_unit_of_work : Given_a_container_composing_a_LocalTessagingEngine
   {
      ConcurrentQueue<int[]> ObservedLists { get; } = [];

      protected with_a_composed_observer_of_numbered_tevents_per_unit_of_work() =>
         ComposeContainerWithEngine(engine => engine.ObserveTevents(observe => observe.ForTeventsPerUnitOfWork((IReadOnlyList<IMyNumberTevent.Published> tevents) =>
                                                                                                          ObservedLists.Enqueue([..tevents.Select(it => it.SequenceNumber)]))));

      protected override async Task InitializeAsyncInternal() => await Engine.AwaitNoTessagesInFlightAsync();

      public class after_one_unit_of_work_publishes_tevents_1_2_and_3 : with_a_composed_observer_of_numbered_tevents_per_unit_of_work
      {
         public after_one_unit_of_work_publishes_tevents_1_2_and_3() => PublishInUnitOfWork(new MyNumberedTevent(1), new MyNumberedTevent(2), new MyNumberedTevent(3));

         [PCT] public void it_observes_them_as_one_list_in_publish_order() => ObservedLists.ToArray().Must().DeepEqual([[1, 2, 3]]);
      }

      public class after_one_unit_of_work_publishes_tevent_1_a_greeting_and_tevent_2 : with_a_composed_observer_of_numbered_tevents_per_unit_of_work
      {
         public after_one_unit_of_work_publishes_tevent_1_a_greeting_and_tevent_2() => PublishInUnitOfWork(new MyNumberedTevent(1), new MySpecialGreetingRequestedTevent(), new MyNumberedTevent(2));

         [PCT] public void the_list_holds_only_the_numbered_tevents() => ObservedLists.ToArray().Must().DeepEqual([[1, 2]]);
      }

      public class after_one_unit_of_work_publishes_only_a_greeting : with_a_composed_observer_of_numbered_tevents_per_unit_of_work
      {
         public after_one_unit_of_work_publishes_only_a_greeting() => PublishInUnitOfWork(new MySpecialGreetingRequestedTevent());

         [PCT] public void it_is_not_called() => ObservedLists.Must().BeEmpty();
      }

      public class after_one_unit_of_work_publishes_tevents_1_and_2_and_the_next_publishes_tevent_3 : with_a_composed_observer_of_numbered_tevents_per_unit_of_work
      {
         public after_one_unit_of_work_publishes_tevents_1_and_2_and_the_next_publishes_tevent_3()
         {
            PublishInUnitOfWork(new MyNumberedTevent(1), new MyNumberedTevent(2));
            PublishInUnitOfWork(new MyNumberedTevent(3));
         }

         [PCT] public void it_observes_two_lists_one_per_unit_of_work() => ObservedLists.ToArray().Must().DeepEqual([[1, 2], [3]]);
      }
   }

   public class with_a_dynamic_observer_of_numbered_tevents_per_unit_of_work : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int[]> _observedLists = [];

      public with_a_dynamic_observer_of_numbered_tevents_per_unit_of_work()
      {
         ComposeContainerWithEngine(_ => {});
         DynamicTeventObservers.ObserveTevents(observe => observe.ForTeventsPerUnitOfWork((IReadOnlyList<IMyNumberTevent.Published> tevents) =>
                                                                                  _observedLists.Enqueue([..tevents.Select(it => it.SequenceNumber)])));
         PublishInUnitOfWork(new MyNumberedTevent(1), new MyNumberedTevent(2));
         PublishInUnitOfWork(new MyNumberedTevent(3));
      }

      protected override async Task InitializeAsyncInternal() => await Engine.AwaitNoTessagesInFlightAsync();

      [PCT] public void it_observes_one_list_of_tevents_per_unit_of_work() => _observedLists.ToArray().Must().DeepEqual([[1, 2], [3]]);
   }
}
