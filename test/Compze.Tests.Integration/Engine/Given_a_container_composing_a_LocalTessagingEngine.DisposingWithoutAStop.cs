using System.Transactions;
using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Autofac;
using Compze.DependencyInjection.Microsoft;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>Only asynchronous disposal can stop the engine and drain its observers.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public abstract class with_an_async_observer_that_still_has_published_tevents_to_observe : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      protected IReadOnlyList<int> ObservedWhenTheDisposalCompleted { get; private set; } = [];

      protected with_an_async_observer_that_still_has_published_tevents_to_observe()
      {
         ComposeContainerWithEngine(engine => engine
            .ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published tevent) =>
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

      public class after_synchronous_disposal_is_refused_and_the_caller_disposes_asynchronously : with_an_async_observer_that_still_has_published_tevents_to_observe
      {
         protected override async Task InitializeAsyncInternal()
         {
            var refusal = Invoking(Container.Dispose).Must().Throw<InvalidOperationException>().Which;
            refusal.Message.Must().Contain(nameof(ILocalTessagingEngine.StopAsync));
            refusal.Message.Must().Contain(nameof(IAsyncDisposable.DisposeAsync));
            Container.Resolve<ILocalTessagingEngine>().Stopped.IsCompleted.Must().BeFalse();
            await Container.DisposeAsync();
            RecordWhatWasObservedWhenTheDisposalCompleted();
         }

         [PCT] public void every_tevent_published_before_the_disposal_has_been_observed_when_the_disposal_completes() =>
            ObservedWhenTheDisposalCompleted.Must().SequenceEqual([1, 2, 3, 4, 5]);
      }
   }

   public class when_an_idle_engine_has_not_stopped : Given_a_container_composing_a_LocalTessagingEngine
   {
      public when_an_idle_engine_has_not_stopped()
      {
         ComposeContainerWithEngine(_ => {});
         Container.Resolve<ILocalTessagingEngine>();
      }

      [PCT] public void synchronous_disposal_is_refused_even_when_there_is_nothing_to_drain() =>
         Invoking(Container.Dispose).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(nameof(ILocalTessagingEngine.StopAsync));
   }

   ///<summary>The service provider of the container that underlies Compze's, disposed directly, bypasses Compze's container and so the<br/>
   /// engine's stop: what the observers had yet to observe is dropped, never silently.</summary>
   public class when_the_service_provider_of_the_underlying_container_is_disposed_directly_while_an_async_observer_still_has_published_tevents_to_observe : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly IThreadGate _observersCalls = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_observersCalls));
      InvalidOperationException? _failureOfTheDisposal;

      public when_the_service_provider_of_the_underlying_container_is_disposed_directly_while_an_async_observer_still_has_published_tevents_to_observe()
      {
         //Each observation takes two seconds, and the disposal begins once the first is under way, in a scope begun before the
         //disposal refuses new ones: so the other four are still queued when the disposal reaches the observers.
         ComposeContainerWithEngine(engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published _) =>
         {
            await _observersCalls.AwaitPassThroughAsync();
            await Task.Delay(TimeSpan.FromSeconds(2));
         })));
         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }
      }

      protected override async Task InitializeAsyncInternal()
      {
         await _observersCalls.AwaitPassedThroughCountEqualToAsync(1);
         try
         {
            await TheServiceProviderOfTheUnderlyingContainer().DisposeAsync();
         }
         catch(InvalidOperationException failure)
         {
            _failureOfTheDisposal = failure;
         }
      }

      IAsyncDisposable TheServiceProviderOfTheUnderlyingContainer() => Container switch
      {
         IMicrosoftContainerInternals microsoft => (IAsyncDisposable)microsoft.ServiceProvider,
         IAutofacContainerInternals autofac     => autofac.Container,
         _                                      => throw new ArgumentOutOfRangeException(nameof(Container), Container.GetType().FullName, "A container of no adapter that this specification knows.")
      };

      [PCT] public void the_disposal_throws_saying_that_tevent_observations_the_observers_had_yet_to_make_were_dropped() =>
         _failureOfTheDisposal.Must().NotBeNull().Actual.Message.Must().Contain("tevent observations its observers had yet to make were dropped");
   }

   ///<summary>The disposal's stop can't wait for the unit of work it runs in, which ends only after the disposal has: nothing commits<br/>
   /// through the engine once its stop has begun, so that unit of work rolls back.</summary>
   public class when_a_unit_of_work_that_has_published_a_tevent_disposes_the_container : Given_a_container_composing_a_LocalTessagingEngine
   {
      Exception _failureOfTheUnitOfWork = null!;
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      bool _theDisposalCompletedInTheUnitOfWork;

      public when_a_unit_of_work_that_has_published_a_tevent_disposes_the_container()
      {
         ComposeContainerWithEngine(engine => engine.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) => _observedSequenceNumbers.Enqueue(tevent.SequenceNumber))));
      }

      protected override async Task InitializeAsyncInternal()
      {
         _failureOfTheUnitOfWork = (await InvokingAsync(() => Container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
         {
            await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyNumberedTevent(1));
            await Container.DisposeAsync();
            _theDisposalCompletedInTheUnitOfWork = true;
         })).Must().ThrowAsync<TransactionAbortedException>()).Which;
      }

      [PCT] public void the_disposal_completes_without_waiting_for_the_unit_of_work() => _theDisposalCompletedInTheUnitOfWork.Must().BeTrue();

      [PCT] public void the_unit_of_work_rolls_back_as_it_would_commit_saying_that_it_disposed_the_engine_it_published_through() =>
         _failureOfTheUnitOfWork.InnerException.Must().NotBeNull().Actual.Message.Must().Contain("The LocalTessagingEngine of the container was disposed in this unit of work, which has published or sent through it");

      [PCT] public void no_observer_observes_the_tevent_it_published() => _observedSequenceNumbers.Must().BeEmpty();
   }
}
