using System.Collections.Concurrent;
using System.Transactions;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.TransactionsBX.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.Tests.Integration.InProcess;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The LocalTessagingEngine composed into a plain container — no endpoint, no host, no transport: the tessage-conversing<br/>
/// heart of one container, declared in one composition block, wiring no remote delivery legs — so every published tevent is<br/>
/// delivered to this process's handlers only, synchronously, within the publisher's transaction, and strictly-local typermedia<br/>
/// executes on the calling thread in the caller's session (the typermedia contexts live in the Typermedia partial).</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine : UniversalTestBase
{
   IDependencyInjectionContainer? _container;

   protected IDependencyInjectionContainer Container
   {
      get
      {
         State.Assert(_container != null, () => $"Compose the context's container first: call {nameof(ComposeContainerWithEngine)} in the nested context's constructor.");
         return _container;
      }
   }

   ///<summary>Each nested context composes its own container: the engine's declaration block is the one and only way handlers get<br/>
   /// into the engine, so a context's handlers are declared at composition — never registered afterward.</summary>
   protected void ComposeContainerWithEngine(Action<ILocalTessagingEngineBuilder> engine) => ComposeContainerWithEngine(_ => {}, engine);

   ///<summary>The form for contexts whose handlers resolve components: <paramref name="components"/> registers them in the same<br/>
   /// container the engine composes into.</summary>
   protected void ComposeContainerWithEngine(Action<IComponentRegistrar> components, Action<ILocalTessagingEngineBuilder> engine)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      components(builder.Registrar);
      builder.Registrar.LocalTessagingEngine(engine);
      _container = builder.Build();
   }

   bool _theContextDisposedTheContainer;

   ///<summary>Disposes the container synchronously, for a context that specifies its disposal: the context's own disposal then leaves it be.</summary>
   protected void DisposeTheContainerSynchronously()
   {
      _theContextDisposedTheContainer = true;
      Container.Dispose();
   }

   ///<summary>Disposes the container asynchronously, for a context that specifies its disposal: the context's own disposal then leaves it be.</summary>
   protected async Task DisposeTheContainerAsync()
   {
      _theContextDisposedTheContainer = true;
      await Container.DisposeAsync();
   }

   ///<summary>Stops the engine, then disposes the container, as an application does, unless the context disposed it.</summary>
   protected override async Task DisposeAsyncInternal()
   {
      if(_container != null && !_theContextDisposedTheContainer) await _container.StopTheEngineAndDisposeAsync();
   }

   public class after_publishing_an_unwrapped_tevent_through_the_unit_of_work_tevent_publisher : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<IMyGreetingTevent.Requested> _receivedBySubscriberToTheTeventsBaseInterface = [];
      readonly List<IPublisherTevent<IMyGreetingTevent.Requested>> _receivedBySubscriberToTheWrapperOfTheTeventsBaseInterface = [];
      readonly List<IMyWeatherTevent.Changed> _receivedBySubscriberToAnUnrelatedTeventInterface = [];
      readonly MySpecialGreetingRequestedTevent _publishedTevent = new();
      readonly int _publishingThreadId;
      int _handlingThreadId;

      public after_publishing_an_unwrapped_tevent_through_the_unit_of_work_tevent_publisher()
      {
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
            .ForTevent((IMyGreetingTevent.Requested tevent) =>
             {
                _receivedBySubscriberToTheTeventsBaseInterface.Add(tevent);
                _handlingThreadId = Environment.CurrentManagedThreadId;
             })
            .ForTevent((IPublisherTevent<IMyGreetingTevent.Requested> wrappedTevent) => _receivedBySubscriberToTheWrapperOfTheTeventsBaseInterface.Add(wrappedTevent))
            .ForTevent((IMyWeatherTevent.Changed tevent) => _receivedBySubscriberToAnUnrelatedTeventInterface.Add(tevent))));

         _publishingThreadId = Environment.CurrentManagedThreadId;
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(_publishedTevent));
      }

      [PCT] public void the_subscriber_to_a_base_interface_of_the_published_tevents_type_receives_the_published_tevent() => _receivedBySubscriberToTheTeventsBaseInterface.Single().Must().ReferenceEqual(_publishedTevent);
      [PCT] public void the_subscriber_to_the_wrapper_of_that_base_interface_receives_the_auto_created_wrapper_wrapping_the_published_tevent() => _receivedBySubscriberToTheWrapperOfTheTeventsBaseInterface.Single().Tevent.Must().ReferenceEqual(_publishedTevent);
      [PCT] public void the_subscriber_runs_synchronously_on_the_publishing_thread() => _handlingThreadId.Must().Be(_publishingThreadId);
      [PCT] public void the_subscriber_to_an_unrelated_tevent_interface_receives_nothing() => _receivedBySubscriberToAnUnrelatedTeventInterface.Must().BeEmpty();
   }

   public class after_publishing_a_tevent_that_handlers_of_its_type_its_base_type_and_that_base_types_wrapper_were_registered_for_in_alternation : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<string> _handlersInTheOrderTheyRan = [];

      public after_publishing_a_tevent_that_handlers_of_its_type_its_base_type_and_that_base_types_wrapper_were_registered_for_in_alternation()
      {
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
            .ForTevent((IMyGreetingTevent.Requested _) => _handlersInTheOrderTheyRan.Add("first, for the base type"))
            .ForTevent((IMyGreetingTevent.SpeciallyRequested _) => _handlersInTheOrderTheyRan.Add("second, for the tevent's type"))
            .ForTevent((IPublisherTevent<IMyGreetingTevent.Requested> _) => _handlersInTheOrderTheyRan.Add("third, for the base type's wrapper"))
            .ForTevent((IMyGreetingTevent.Requested _) => _handlersInTheOrderTheyRan.Add("fourth, for the base type again"))));

         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent()));
      }

      [PCT] public void every_handler_runs_in_the_order_it_was_registered() =>
         _handlersInTheOrderTheyRan.Must().SequenceEqual(["first, for the base type", "second, for the tevent's type", "third, for the base type's wrapper", "fourth, for the base type again"]);
   }

   public class when_best_effort_and_exactly_once_subscriptions_are_registered_in_alternation : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<string> _handled = [];

      public when_best_effort_and_exactly_once_subscriptions_are_registered_in_alternation() =>
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle =>
         {
            handle.BestEffortTevents.ForTevent((IRemotableTevent _) => _handled.Add("first broad subscription"));
            handle.ExactlyOnceTevents.ForTevent((IExactlyOnceTevent _) =>
            {
               _handled.Add("exactly-once subscription");
               return Task.CompletedTask;
            });
            handle.BestEffortTevents.ForTevent((IRemotableTevent _) => _handled.Add("last broad subscription"));
         }));

      [PCT] public async Task publishing_an_exactly_once_tevent_runs_all_matching_handlers_in_registration_order()
      {
         await Container.RootResolver.Resolve<IIndependentTeventPublisher>().PublishAsync(new ExactlyOnceTevent());
         _handled.Must().SequenceEqual(["first broad subscription", "exactly-once subscription", "last broad subscription"]);
      }

      sealed class ExactlyOnceTevent : IExactlyOnceTevent
      {
         public TessageId Id { get; } = TessageId.New();
      }
   }

   public class after_a_taggregate_of_a_memory_image_state_store_publishes_a_tevent : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<IStoredVocabTevent> _receivedBySubscriberToTheTaggregatesTeventInterface = [];
      readonly List<IStoredVocabTevent<IStoredVocabTevent>> _receivedBySubscriberToTheTaggregatesWrapperTeventInterface = [];

      public after_a_taggregate_of_a_memory_image_state_store_publishes_a_tevent()
      {
         //A taggregate's tevent declares no delivery guarantee of its own, so synchronous handlers subscribe to it, and the taggregate publishes it synchronously.
         ComposeContainerWithEngine(components => components.RequireIntegrationTestTypeMappings()
                                                            .CurrentTestsSerializersIfNotClonedContainer()
                                                            .MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))),
                                    engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
                                       .ForTevent((IStoredVocabTevent tevent) => _receivedBySubscriberToTheTaggregatesTeventInterface.Add(tevent))
                                       .ForTevent((IStoredVocabTevent<IStoredVocabTevent> wrappedTevent) => _receivedBySubscriberToTheTaggregatesWrapperTeventInterface.Add(wrappedTevent))));

         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => StoredVocab.Create(unitOfWork.TaggregateStoreUpdater(), EntityId.New(), "taberu"));
      }

      [PCT] public void the_subscriber_to_the_taggregates_tevent_interface_receives_the_tevent_the_taggregate_published() =>
         _receivedBySubscriberToTheTaggregatesTeventInterface.Single().Must().Satisfy(it => it is IStoredVocabTevent.Created { Question: "taberu" });

      [PCT] public void the_subscriber_to_the_taggregates_wrapper_tevent_interface_receives_the_wrapper_of_that_same_tevent() =>
         _receivedBySubscriberToTheTaggregatesWrapperTeventInterface.Single().Tevent.Must().ReferenceEqual(_receivedBySubscriberToTheTaggregatesTeventInterface.Single());
   }

   public class after_publishing_a_tevent_inside_a_transaction_that_rolls_back : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<IMyGreetingTevent.Requested> _receivedBySubscriber = [];
      readonly List<IMyGreetingTevent.Requested> _observedByObserver = [];
      readonly MySpecialGreetingRequestedTevent _publishedTevent = new();

      public after_publishing_a_tevent_inside_a_transaction_that_rolls_back()
      {
         ComposeContainerWithEngine(engine => engine
            .RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent((IMyGreetingTevent.Requested tevent) => _receivedBySubscriber.Add(tevent)))
            .ObserveTevents(observe => observe.ForTevent((IMyGreetingTevent.Requested tevent) => _observedByObserver.Add(tevent))));

         Invoking(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
                       {
                          Transaction.Current!.FailOnPrepare();
                          unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(_publishedTevent);
                       }))
                      .Must().Throw<TransactionAbortedException>();
      }

      [PCT] public void the_subscriber_received_the_tevent_inside_the_doomed_transaction() => _receivedBySubscriber.Single().Must().ReferenceEqual(_publishedTevent);
      //Deterministic without any waiting: a tevent is queued for its observers only when its publishing unit of work commits, and this one never did.
      [PCT] public void the_observer_observed_nothing_because_observers_observe_committed_facts_only() => _observedByObserver.Must().BeEmpty();
   }

   public class after_publishing_a_tevent_that_an_observer_observes : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<IMyGreetingTevent.Requested> _observedTevents = [];
      readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(10), nameof(_observerGate));
      readonly MySpecialGreetingRequestedTevent _publishedTevent = new();
      bool _observedOnThePublishingThreadWhileItPublished;

      ///<summary>True on the publishing thread for exactly as long as it publishes. Comparing thread ids instead would mistake the<br/>
      /// thread pool reusing the publishing thread, once it is done publishing, for the observer running on it.</summary>
      [ThreadStatic] static bool _isPublishingOnThisThread;

      public after_publishing_a_tevent_that_an_observer_observes()
      {
         ComposeContainerWithEngine(engine => engine
            .ObserveTevents(observe => observe.ForTevent((IMyGreetingTevent.Requested tevent) =>
             {
                _observedTevents.Add(tevent);
                _observedOnThePublishingThreadWhileItPublished = _isPublishingOnThisThread;
                _observerGate.AwaitPassThrough();
             })));

         _isPublishingOnThisThread = true;
         try
         {
            Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(_publishedTevent));
         }
         finally
         {
            _isPublishingOnThisThread = false;
         }
      }

      protected override async Task InitializeAsyncInternal() => await _observerGate.AwaitPassedThroughCountEqualToAsync(1);

      [PCT] public void the_observer_observes_the_committed_tevent() => _observedTevents.Single().Must().ReferenceEqual(_publishedTevent);
      [PCT] public void the_observer_runs_off_the_publishing_thread() => _observedOnThePublishingThreadWhileItPublished.Must().BeFalse();
   }

   public class after_publishing_five_numbered_tevents_in_five_consecutive_units_of_work : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<int> _observedSequenceNumbers = [];
      readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(10), nameof(_observerGate));

      public after_publishing_five_numbered_tevents_in_five_consecutive_units_of_work()
      {
         ComposeContainerWithEngine(engine => engine
            .ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) =>
             {
                _observedSequenceNumbers.Add(tevent.SequenceNumber);
                _observerGate.AwaitPassThrough();
             })));

         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }
      }

      protected override async Task InitializeAsyncInternal() => await _observerGate.AwaitPassedThroughCountEqualToAsync(5);

      [PCT] public void the_observer_observes_them_in_publish_order_because_observation_dispatch_is_per_observer_FIFO() =>
         _observedSequenceNumbers.Must().SequenceEqual([1, 2, 3, 4, 5]);
   }

   public class after_publishing_five_numbered_tevents_to_an_async_observer_that_awaits_longer_the_earlier_the_tevent : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(10), nameof(_observerGate));

      public after_publishing_five_numbered_tevents_to_an_async_observer_that_awaits_longer_the_earlier_the_tevent()
      {
         //The earlier the tevent, the longer the observer awaits before recording it, so observations that ran side by side
         //would record the tevents in reverse.
         ComposeContainerWithEngine(engine => engine
            .ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published tevent) =>
             {
                await Task.Delay(TimeSpan.FromMilliseconds((6 - tevent.SequenceNumber) * 20));
                _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
                await _observerGate.AwaitPassThroughAsync();
             })));

         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }
      }

      protected override async Task InitializeAsyncInternal() => await _observerGate.AwaitPassedThroughCountEqualToAsync(5);

      [PCT] public void the_observer_observes_them_in_publish_order_because_its_queue_awaits_each_observation_before_taking_the_next() =>
         _observedSequenceNumbers.Must().SequenceEqual([1, 2, 3, 4, 5]);
   }

   public class after_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      int[] _observedWhenTheStopCompleted = [];

      public after_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe()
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

      protected override async Task InitializeAsyncInternal()
      {
         await Container.RootResolver.Resolve<ILocalTessagingEngine>().StopAsync();
         _observedWhenTheStopCompleted = [.._observedSequenceNumbers];
      }

      [PCT] public void every_tevent_published_before_the_stop_has_been_observed_when_the_stop_completes() =>
         _observedWhenTheStopCompleted.Must().SequenceEqual([1, 2, 3, 4, 5]);

      [PCT] public void publishing_afterwards_throws_stating_that_the_engine_has_stopped() =>
         Invoking(() => Container.RootResolver.Resolve<IIndependentTeventPublisher>().Publish(new MyNumberedTevent(6)))
            .Must().Throw<Exception>()
            .Which.Message.Must().Contain("has stopped");
   }

   public class after_awaiting_no_tessages_in_flight_while_an_async_observer_still_has_published_tevents_to_observe : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      int[] _observedWhenTheWaitCompleted = [];
      int[] _observedWhenASecondWaitCompleted = [];

      public after_awaiting_no_tessages_in_flight_while_an_async_observer_still_has_published_tevents_to_observe()
      {
         ComposeContainerWithEngine(engine => engine
            .ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published tevent) =>
             {
                await Task.Delay(TimeSpan.FromMilliseconds(50));
                _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
             })));

         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++) Publish(new MyNumberedTevent(sequenceNumber));
      }

      protected override async Task InitializeAsyncInternal()
      {
         var engine = Container.RootResolver.Resolve<ILocalTessagingEngine>();
         await engine.AwaitNoTessagesInFlightAsync();
         _observedWhenTheWaitCompleted = [.._observedSequenceNumbers];

         Publish(new MyNumberedTevent(6));
         await engine.AwaitNoTessagesInFlightAsync();
         _observedWhenASecondWaitCompleted = [.._observedSequenceNumbers];
      }

      void Publish(MyNumberedTevent tevent) => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(tevent));

      [PCT] public void every_tevent_published_before_the_wait_has_been_observed_when_the_wait_completes() =>
         _observedWhenTheWaitCompleted.Must().SequenceEqual([1, 2, 3, 4, 5]);

      [PCT] public void the_engine_goes_on_running_so_a_tevent_published_afterwards_is_observed_too() =>
         _observedWhenASecondWaitCompleted.Must().SequenceEqual([1, 2, 3, 4, 5, 6]);
   }

   ///<summary>The observers' work is done once the engine has stopped, so a synchronous disposal waits for nothing and disposes every<br/>
   /// component on the thread that disposes the container.</summary>
   public class after_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe_and_then_disposing_the_container_synchronously : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly DisposalThreadRecorder _componentCreatedBeforeTheEngine;
      int _disposingThreadId;

      public after_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe_and_then_disposing_the_container_synchronously()
      {
         ComposeContainerWithEngine(components => components.Register(Singleton.For<DisposalThreadRecorder>().CreatedBy(() => new DisposalThreadRecorder())),
                                    engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published _) => await Task.Delay(TimeSpan.FromMilliseconds(50)))));

         //Created before the engine's components, so the container disposes it after them.
         _componentCreatedBeforeTheEngine = Container.RootResolver.Resolve<DisposalThreadRecorder>();
         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }
      }

      protected override async Task InitializeAsyncInternal()
      {
         await Container.RootResolver.Resolve<ILocalTessagingEngine>().StopAsync();
         _disposingThreadId = Environment.CurrentManagedThreadId;
         DisposeTheContainerSynchronously();
      }

      [PCT] public void the_container_disposes_a_component_created_before_the_engine_on_the_thread_that_disposes_the_container() =>
         _componentCreatedBeforeTheEngine.DisposedOnThreadId.Must().Be(_disposingThreadId);

      class DisposalThreadRecorder : IDisposable
      {
         public int? DisposedOnThreadId { get; private set; }
         public void Dispose() => DisposedOnThreadId = Environment.CurrentManagedThreadId;
      }
   }

   public class after_publishing_a_tevent_when_the_first_of_two_observers_throws : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<IMyGreetingTevent.Requested> _receivedBySubscriber = [];
      readonly List<IMyGreetingTevent.Requested> _observedBySecondObserver = [];
      readonly IThreadGate _secondObserverGate = IThreadGate.NewOpen(WaitTimeout.Seconds(10), nameof(_secondObserverGate));
      readonly MySpecialGreetingRequestedTevent _publishedTevent = new();

      public after_publishing_a_tevent_when_the_first_of_two_observers_throws()
      {
         ComposeContainerWithEngine(engine => engine
            .RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent((IMyGreetingTevent.Requested tevent) => _receivedBySubscriber.Add(tevent)))
            .ObserveTevents(observe => observe
               .ForTevent((IMyGreetingTevent.Requested _) => throw new Exception("thrown by the first observer"))
               .ForTevent((IMyGreetingTevent.Requested tevent) =>
                {
                   _observedBySecondObserver.Add(tevent);
                   _secondObserverGate.AwaitPassThrough();
                })));

         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(_publishedTevent));
      }

      protected override async Task InitializeAsyncInternal() => await _secondObserverGate.AwaitPassedThroughCountEqualToAsync(1);

      [PCT] public void the_publish_completes_and_the_subscriber_receives_the_tevent() => _receivedBySubscriber.Single().Must().ReferenceEqual(_publishedTevent);
      [PCT] public void the_second_observer_still_observes_the_tevent() => _observedBySecondObserver.Single().Must().ReferenceEqual(_publishedTevent);
   }

   public class after_publishing_a_tevent_through_the_independent_tevent_publisher_resolved_from_the_root : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<IMyGreetingTevent.Requested> _receivedBySubscriber = [];
      readonly MySpecialGreetingRequestedTevent _publishedTevent = new();

      public after_publishing_a_tevent_through_the_independent_tevent_publisher_resolved_from_the_root()
      {
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents.ForTevent((IMyGreetingTevent.Requested tevent) => _receivedBySubscriber.Add(tevent))));
         Container.RootResolver.Resolve<IIndependentTeventPublisher>().Publish(_publishedTevent);
      }

      [PCT] public void the_subscriber_receives_the_published_tevent() => _receivedBySubscriber.Single().Must().ReferenceEqual(_publishedTevent);
   }

   ///<summary>Composes a subscriber to every taggregate's tevent, to specify that a publisher refuses one before any subscriber receives it.</summary>
   public abstract class a_tevent_publisher : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly List<ITaggregateTevent> _receivedBySubscriberToEveryTaggregatesTevent = [];

      protected a_tevent_publisher() => ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
         .ForTevent((ITaggregateTevent tevent) => _receivedBySubscriberToEveryTaggregatesTevent.Add(tevent))));

      private protected static MyTaggregateTevent ATaggregatesTevent() => new();

      private protected static TaggregateTevent<MyTaggregateTevent> ATaggregatesTeventInItsWrapperTevent() => new(new MyTaggregateTevent());

      private protected void AssertRefusesItBeforeAnySubscriberReceivesIt(Action publish)
      {
         Invoking(publish).Must().Throw<ArgumentException>().Which.Message.Must().Contain("is a taggregate tevent, which only its taggregate publishes");
         _receivedBySubscriberToEveryTaggregatesTevent.Must().BeEmpty();
      }

      private protected async Task AssertRefusesItBeforeAnySubscriberReceivesItAsync(Func<Task> publish)
      {
         (await InvokingAsync(publish).Must().ThrowAsync<ArgumentException>()).Which.Message.Must().Contain("is a taggregate tevent, which only its taggregate publishes");
         _receivedBySubscriberToEveryTaggregatesTevent.Must().BeEmpty();
      }
   }

   public class the_independent_tevent_publisher : a_tevent_publisher
   {
      IIndependentTeventPublisher Publisher => Container.RootResolver.Resolve<IIndependentTeventPublisher>();

      [PCT] public void throws_when_called_from_within_an_ambient_transaction() =>
         Invoking(() =>
                 {
                    using var transactionScope = new TransactionScope();
                    Publisher.Publish(new MySpecialGreetingRequestedTevent());
                 })
                .Must().Throw<Exception>()
                .Which.Message.Must().Contain("ambient transaction");

#pragma warning disable CompzeTeventive0007 // These specifications publish a taggregate's tevent from outside any taggregate on purpose: that is what they specify the publisher refuses.
      [PCT] public void Publish_refuses_a_taggregates_tevent_with_an_ArgumentException_before_any_subscriber_receives_it() =>
         AssertRefusesItBeforeAnySubscriberReceivesIt(() => Publisher.Publish(ATaggregatesTevent()));

      [PCT] public void Publish_refuses_a_taggregates_tevent_in_its_wrapper_tevent_with_an_ArgumentException_before_any_subscriber_receives_it() =>
         AssertRefusesItBeforeAnySubscriberReceivesIt(() => Publisher.Publish(ATaggregatesTeventInItsWrapperTevent()));

      [PCT] public Task PublishAsync_refuses_a_taggregates_tevent_with_an_ArgumentException_before_any_subscriber_receives_it() =>
         AssertRefusesItBeforeAnySubscriberReceivesItAsync(() => Publisher.PublishAsync(ATaggregatesTevent()));

      [PCT] public Task PublishAsync_refuses_a_taggregates_tevent_in_its_wrapper_tevent_with_an_ArgumentException_before_any_subscriber_receives_it() =>
         AssertRefusesItBeforeAnySubscriberReceivesItAsync(() => Publisher.PublishAsync(ATaggregatesTeventInItsWrapperTevent()));
#pragma warning restore CompzeTeventive0007
   }

   public class the_unit_of_work_tevent_publisher : a_tevent_publisher
   {
      [PCT] public void throws_when_publishing_outside_an_ambient_transaction() =>
         Container.ScopeFactory.ExecuteInIsolatedScope(scope =>
            Invoking(() => scope.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent()))
                          .Must().Throw<Exception>()
                          .Which.Message.Must().Contain("ambient transaction"));

#pragma warning disable CompzeTeventive0007 // These specifications publish a taggregate's tevent from outside any taggregate on purpose: that is what they specify the publisher refuses.
      [PCT] public void Publish_refuses_a_taggregates_tevent_with_an_ArgumentException_before_any_subscriber_receives_it() =>
         AssertRefusesItBeforeAnySubscriberReceivesIt(() => InAUnitOfWork(publisher => publisher.Publish(ATaggregatesTevent())));

      [PCT] public void Publish_refuses_a_taggregates_tevent_in_its_wrapper_tevent_with_an_ArgumentException_before_any_subscriber_receives_it() =>
         AssertRefusesItBeforeAnySubscriberReceivesIt(() => InAUnitOfWork(publisher => publisher.Publish(ATaggregatesTeventInItsWrapperTevent())));

      [PCT] public Task PublishAsync_refuses_a_taggregates_tevent_with_an_ArgumentException_before_any_subscriber_receives_it() =>
         AssertRefusesItBeforeAnySubscriberReceivesItAsync(() => InAUnitOfWorkAsync(publisher => publisher.PublishAsync(ATaggregatesTevent())));

      [PCT] public Task PublishAsync_refuses_a_taggregates_tevent_in_its_wrapper_tevent_with_an_ArgumentException_before_any_subscriber_receives_it() =>
         AssertRefusesItBeforeAnySubscriberReceivesItAsync(() => InAUnitOfWorkAsync(publisher => publisher.PublishAsync(ATaggregatesTeventInItsWrapperTevent())));
#pragma warning restore CompzeTeventive0007

      void InAUnitOfWork(Action<IUnitOfWorkTeventPublisher> publish) =>
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => publish(unitOfWork.Resolve<IUnitOfWorkTeventPublisher>()));

      Task InAUnitOfWorkAsync(Func<IUnitOfWorkTeventPublisher, Task> publish) =>
         Container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await publish(unitOfWork.Resolve<IUnitOfWorkTeventPublisher>()));
   }

   public class composing_a_second_engine_into_the_same_container : Given_a_container_composing_a_LocalTessagingEngine
   {
      [PCT] public void explodes_stating_exactly_one_engine_per_container()
      {
         var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
         builder.Registrar.LocalTessagingEngine(_ => {});
         Invoking(() => builder.Registrar.LocalTessagingEngine(_ => {}))
            .Must().Throw<Exception>()
            .Which.Message.Must().Contain("exactly one engine per container");
      }
   }

   public class when_a_registration_callback_throws : Given_a_container_composing_a_LocalTessagingEngine
   {
      [PCT] public void its_registrar_refuses_further_registration_even_before_the_engine_is_built() =>
         ComposeContainerWithEngine(engine =>
         {
            IBestEffortTeventHandlerRegistrar escaped = null!;
            Invoking(() => engine.RegisterTessageBusHandlers(handle =>
            {
               escaped = handle.BestEffortTevents;
               throw new InvalidOperationException("Registration failed.");
            })).Must().Throw<InvalidOperationException>().Which.Message.Must().Be("Registration failed.");

            Invoking(() => escaped.ForTevent((IMyGreetingTevent.Requested _) => {}))
               .Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("the registrar exists only inside it");
         });
   }

   public class a_registrar_held_beyond_its_declaration_callback : Given_a_container_composing_a_LocalTessagingEngine
   {
      IBestEffortTeventHandlerRegistrar _escapedRegistrar = null!;

      public a_registrar_held_beyond_its_declaration_callback() =>
         ComposeContainerWithEngine(engine => engine.RegisterTessageBusHandlers(handle => _escapedRegistrar = handle.BestEffortTevents));

      [PCT] public void explodes_when_used_stating_that_the_registrar_exists_only_inside_its_callback() =>
         Invoking(() => _escapedRegistrar.ForTevent((IMyGreetingTevent.Requested _) => {}))
            .Must().Throw<Exception>()
            .Which.Message.Must().Contain("the registrar exists only inside it");
   }
}
