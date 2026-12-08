using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>A container disposed without the engine's stop (<see cref="ILocalTessagingEngine.StopAsync"/>) first: its disposal does the<br/>
/// stop's job, so every tevent committed before it is observed before the disposal completes, disposed synchronously or asynchronously.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public abstract class with_an_async_observer_that_still_has_published_tevents_to_observe : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      protected IReadOnlyList<int> ObservedWhenTheDisposalCompleted { get; private set; } = [];

      protected with_an_async_observer_that_still_has_published_tevents_to_observe()
      {
         ComposeContainerWithEngine(engine => engine
            .ObserveTevents(observe => observe.ForTevent(async (IMyNumberedTevent tevent) =>
             {
                await Task.Delay(TimeSpan.FromMilliseconds(50));
                _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
             })));

         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }
      }

      protected void RecordWhatWasObservedWhenTheDisposalCompleted() => ObservedWhenTheDisposalCompleted = [.._observedSequenceNumbers];

      public class after_disposing_the_container_asynchronously_without_stopping_the_engine : with_an_async_observer_that_still_has_published_tevents_to_observe
      {
         protected override async Task InitializeAsyncInternal()
         {
            await Container.DisposeAsync();
            RecordWhatWasObservedWhenTheDisposalCompleted();
         }

         [PCT] public void every_tevent_published_before_the_disposal_has_been_observed_when_the_disposal_completes() =>
            ObservedWhenTheDisposalCompleted.Must().SequenceEqual([1, 2, 3, 4, 5]);
      }

      public class after_disposing_the_container_synchronously_without_stopping_the_engine : with_an_async_observer_that_still_has_published_tevents_to_observe
      {
         protected override Task InitializeAsyncInternal()
         {
            Container.Dispose();
            RecordWhatWasObservedWhenTheDisposalCompleted();
            return Task.CompletedTask;
         }

         [PCT] public void every_tevent_published_before_the_disposal_has_been_observed_when_the_disposal_completes() =>
            ObservedWhenTheDisposalCompleted.Must().SequenceEqual([1, 2, 3, 4, 5]);
      }
   }

   ///<summary>The disposal's stop can't wait for the unit of work it runs in, which ends only after the disposal has.</summary>
   public class when_a_unit_of_work_that_has_published_a_tevent_disposes_the_container_and_then_commits : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly Exception _failureOfTheUnitOfWork;
      bool _theDisposalCompletedInTheUnitOfWork;

      public when_a_unit_of_work_that_has_published_a_tevent_disposes_the_container_and_then_commits()
      {
         ComposeContainerWithEngine(engine => engine.ObserveTevents(observe => observe.ForTevent((IMyNumberedTevent _) => {})));
         _failureOfTheUnitOfWork = Invoking(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
                                   {
                                      unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyNumberedTevent(1));
                                      Container.Dispose();
                                      _theDisposalCompletedInTheUnitOfWork = true;
                                   }))
                                  .Must().Throw<Exception>().Which;
      }

      [PCT] public void the_disposal_completes_without_waiting_for_the_unit_of_work() => _theDisposalCompletedInTheUnitOfWork.Must().BeTrue();

      [PCT] public void the_units_of_work_commit_throws_saying_that_no_observer_will_observe_its_tevent() =>
         _failureOfTheUnitOfWork.Message.Must().Contain("no observer will observe");
   }
}
