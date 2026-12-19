using System.Collections.Concurrent;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.Internals.SystemBX.TransactionsBX.Testing;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>Observers observe tevents in the order their units of work committed, also when the unit of work that committed first<br/>
/// is held up after its commit, as it completes, before its commit hooks have run, while one after it commits. A unit of work<br/>
/// that rolls back as it prepares to commit holds up none of those after it.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public class with_an_observer_of_each_numbered_tevent_and_one_of_each_unit_of_works : Given_a_container_composing_a_LocalTessagingEngine
   {
      ConcurrentQueue<int> ObservedOneByOne { get; } = [];
      ConcurrentQueue<int[]> ObservedByUnitOfWork { get; } = [];

      protected with_an_observer_of_each_numbered_tevent_and_one_of_each_unit_of_works() =>
         ComposeContainerWithEngine(engine => engine.ObserveTevents(observe => observe
                                                                       .ForTevent((IMyNumberTevent.Published tevent) => ObservedOneByOne.Enqueue(tevent.SequenceNumber))
                                                                       .ForTeventsOfEachUnitOfWork((IReadOnlyList<IMyNumberTevent.Published> tevents) => ObservedByUnitOfWork.Enqueue([..tevents.Select(it => it.SequenceNumber)]))));

      public class when_a_unit_of_work_commits_tevent_2_while_the_one_that_committed_tevent_1_before_it_is_held_as_it_completes : with_an_observer_of_each_numbered_tevent_and_one_of_each_unit_of_works
      {
         readonly IThreadGate _asTheFirstUnitOfWorkCompletes = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "AsTheFirstUnitOfWorkCompletes");

         protected override async Task InitializeAsyncInternal()
         {
            var first = Task.RunOnDedicatedThreadAsync(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
            {
               //Registered before the publish, so that it runs before what the engine registers for the unit of work's completion.
               Transaction.Current!.TransactionCompleted += (_, _) => _asTheFirstUnitOfWorkCompletes.AwaitPassThrough();
               unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyNumberedTevent(1));
            }));
            try
            {
               await _asTheFirstUnitOfWorkCompletes.AwaitQueueLengthEqualToAsync(1);
               PublishInAUnitOfWork(new MyNumberedTevent(2));
            }
            finally { _asTheFirstUnitOfWorkCompletes.Open(); }

            await first;
            await Engine.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void the_observer_of_each_tevent_observes_tevent_1_before_tevent_2() => ObservedOneByOne.Must().SequenceEqual([1, 2]);
         [PCT] public void the_observer_of_each_unit_of_works_tevents_observes_the_first_ones_before_the_seconds() => ObservedByUnitOfWork.ToArray().Must().DeepEqual([[1], [2]]);
      }

      public class when_a_unit_of_work_that_published_tevent_1_rolls_back_as_it_prepares_to_commit_and_the_next_commits_tevent_2 : with_an_observer_of_each_numbered_tevent_and_one_of_each_unit_of_works
      {
         protected override async Task InitializeAsyncInternal()
         {
            Invoking(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
                          {
                             unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyNumberedTevent(1));
                             //Its prepare fails after the engine's, which the publish enlisted first.
                             Transaction.Current!.FailOnPrepare();
                          }))
              .Must().Throw<TransactionAbortedException>();
            PublishInAUnitOfWork(new MyNumberedTevent(2));
            await Engine.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void the_observer_of_each_tevent_observes_tevent_2_alone() => ObservedOneByOne.Must().SequenceEqual([2]);
         [PCT] public void the_observer_of_each_unit_of_works_tevents_observes_the_seconds_alone() => ObservedByUnitOfWork.ToArray().Must().DeepEqual([[2]]);
      }
   }
}
