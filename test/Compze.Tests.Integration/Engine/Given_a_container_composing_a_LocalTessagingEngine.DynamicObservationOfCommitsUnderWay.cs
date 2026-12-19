using System.Collections.Concurrent;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.Tests.Integration.Transactions;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>A dynamic observer created while the commit of a unit of work is under way: the unit of work has prepared to commit, and<br/>
/// so has taken its places in the queues of the observers there were, and its transaction has yet to complete. The observer observes<br/>
/// it if it commits, in the order the observers there were observe it, and nothing of it if it rolls back. Each such unit of work<br/>
/// here is held as it prepares, by a participant of the specification's own, which enlists after the publish and so prepares after<br/>
/// the engine's participant.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public class with_an_observer_of_numbered_tevents_composed_with_the_engine : Given_a_container_composing_a_LocalTessagingEngine
   {
      ConcurrentQueue<int> ObservedByTheComposedObserver { get; } = [];
      ConcurrentQueue<int> ObservedByTheDynamicObserver { get; } = [];

      protected with_an_observer_of_numbered_tevents_composed_with_the_engine() =>
         ComposeContainerWithEngine(engine => engine.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) => ObservedByTheComposedObserver.Enqueue(tevent.SequenceNumber))));

      void CreateTheDynamicObserver() =>
         DynamicTeventObservers.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) => ObservedByTheDynamicObserver.Enqueue(tevent.SequenceNumber)));

      ///<summary>Runs, on a thread of its own, a unit of work that publishes tevent <paramref name="sequenceNumber"/> and whose commit<br/>
      /// <paramref name="heldCommit"/> holds, after <paramref name="beforeItCommits"/> has returned.</summary>
      Task PublishInAUnitOfWorkWhoseCommitIsHeldAsync(int sequenceNumber, ParticipantThatHoldsTheCommitAsItPrepares heldCommit, Action? beforeItCommits = null) =>
         Task.RunOnDedicatedThreadAsync(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyNumberedTevent(sequenceNumber));
            heldCommit.EnlistInTheAmbientTransaction();
            beforeItCommits?.Invoke();
         }));

      public class when_a_dynamic_observer_is_created_while_the_commit_of_a_unit_of_work_that_published_tevent_1_is_under_way : with_an_observer_of_numbered_tevents_composed_with_the_engine
      {
         readonly ParticipantThatHoldsTheCommitAsItPrepares _heldCommit = new();

         ///<summary>The unit of work that publishes tevent 1, on a thread of its own.</summary>
         protected Task TheUnitOfWork { get; private set; } = Task.CompletedTask;

         ///<summary>Creates the dynamic observer while the commit of <see cref="TheUnitOfWork"/> is held, then lets it go with<br/>
         /// <paramref name="end"/>.</summary>
         async Task CreateTheDynamicObserverWhileTheCommitIsUnderWayThenAsync(Action<ParticipantThatHoldsTheCommitAsItPrepares> end)
         {
            TheUnitOfWork = PublishInAUnitOfWorkWhoseCommitIsHeldAsync(1, _heldCommit);
            await _heldCommit.HoldsTheCommitAsync();
            CreateTheDynamicObserver();
            end(_heldCommit);
         }

         public class and_the_unit_of_work_commits : when_a_dynamic_observer_is_created_while_the_commit_of_a_unit_of_work_that_published_tevent_1_is_under_way
         {
            protected override async Task InitializeAsyncInternal()
            {
               await CreateTheDynamicObserverWhileTheCommitIsUnderWayThenAsync(heldCommit => heldCommit.LetItCommit());
               await TheUnitOfWork;
               await Engine.AwaitNoTessagesInFlightAsync();
            }

            [PCT] public void the_composed_observer_observes_tevent_1() => ObservedByTheComposedObserver.Must().SequenceEqual([1]);
            [PCT] public void the_dynamic_observer_observes_tevent_1_too() => ObservedByTheDynamicObserver.Must().SequenceEqual([1]);
         }

         public class and_the_unit_of_work_rolls_back_and_one_after_it_commits_tevent_2 : when_a_dynamic_observer_is_created_while_the_commit_of_a_unit_of_work_that_published_tevent_1_is_under_way
         {
            protected override async Task InitializeAsyncInternal()
            {
               await CreateTheDynamicObserverWhileTheCommitIsUnderWayThenAsync(heldCommit => heldCommit.RollItBack());
               await InvokingAsync(async () => await TheUnitOfWork).Must().ThrowAsync<TransactionAbortedException>();
               PublishInAUnitOfWork(new MyNumberedTevent(2));
               await Engine.AwaitNoTessagesInFlightAsync();
            }

            [PCT] public void the_composed_observer_observes_tevent_2_alone() => ObservedByTheComposedObserver.Must().SequenceEqual([2]);
            [PCT] public void the_dynamic_observer_observes_tevent_2_alone_too() => ObservedByTheDynamicObserver.Must().SequenceEqual([2]);
         }
      }

      ///<summary>The unit of work that publishes tevent 1 publishes first, and prepares to commit after the one that publishes tevent 2:<br/>
      /// the observers observe tevent 2 first, the order of the commits, not that of the publishes.</summary>
      public class when_a_dynamic_observer_is_created_while_the_commits_of_units_of_work_that_published_tevents_1_and_2_are_under_way_tevent_2s_ahead : with_an_observer_of_numbered_tevents_composed_with_the_engine
      {
         readonly IThreadGate _beforeTheFirstCommits = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "BeforeTheFirstCommits");
         readonly ParticipantThatHoldsTheCommitAsItPrepares _theFirstsHeldCommit = new();
         readonly ParticipantThatHoldsTheCommitAsItPrepares _theSecondsHeldCommit = new();

         protected override async Task InitializeAsyncInternal()
         {
            var first = PublishInAUnitOfWorkWhoseCommitIsHeldAsync(1, _theFirstsHeldCommit, beforeItCommits: () => _beforeTheFirstCommits.AwaitPassThrough());
            await _beforeTheFirstCommits.AwaitQueueLengthEqualToAsync(1);
            var second = PublishInAUnitOfWorkWhoseCommitIsHeldAsync(2, _theSecondsHeldCommit);
            await _theSecondsHeldCommit.HoldsTheCommitAsync();
            _beforeTheFirstCommits.Open();
            await _theFirstsHeldCommit.HoldsTheCommitAsync();

            CreateTheDynamicObserver();

            _theSecondsHeldCommit.LetItCommit();
            await second;
            _theFirstsHeldCommit.LetItCommit();
            await first;
            await Engine.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void the_composed_observer_observes_tevent_2_then_tevent_1() => ObservedByTheComposedObserver.Must().SequenceEqual([2, 1]);
         [PCT] public void the_dynamic_observer_observes_them_in_that_order_too() => ObservedByTheDynamicObserver.Must().SequenceEqual([2, 1]);
      }
   }
}
