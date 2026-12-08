using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Teventive;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping vocab and sentences in memory, with a LocalTessagingEngine dispatching what they publish.</summary>
public class Given_a_memory_image_state_store : UniversalTestBase
{
   IDependencyInjectionContainer? _container;
   IComponentRegistrar? _registrar;
   IDependencyInjectionContainer Container => _container!;
   EntityId VocabId { get; } = new(Guid.NewGuid());
   ConcurrentQueue<string> ParticipationLog { get; } = new();
   ConcurrentQueue<string> ObservationLog { get; } = new();

   void Compose(Action<IBestEffortTeventHandlerRegistrar>? participation = null, Action<ITeventObservationRegistrar>? observation = null, Action<MemoryImageStateStoreBuilder>? declare = null, Action<IComponentRegistrar>? register = null)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      _registrar = builder.Registrar;
      builder.Registrar.RequireIntegrationTestTypeMappings();
      register?.Invoke(builder.Registrar);
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(declare ?? (store => store.Taggregate(() => new StoredVocab()).Taggregate(() => new StoredSentence())));
      builder.Registrar.LocalTessagingEngine(engine =>
      {
         if(participation != null) engine.RegisterTessageBusHandlers(handle => participation(handle.BestEffortTevents));
         if(observation != null) engine.ObserveTevents(observation);
      });
      _container = builder.Build();
   }

   void InUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   ITaggregateStoreReader Reader => Container.RootResolver.Resolve<ITaggregateStoreReader>();

   StoredVocab CommittedVocab(EntityId id) => Reader.Get<StoredVocab>(id);

   async Task WaitForTheObserversAsync() => await Container.RootResolver.Resolve<ILocalTessagingEngine>().AwaitNoTessagesInFlightAsync();

   ///<summary>Runs <paramref name="read"/> on a thread of its own, with no ambient transaction flowing to it. Not a task: waiting<br/>
   /// for a task that hasn't started may run it inline, on the waiting thread, inside the transaction.</summary>
   static TResult OnAThreadOutsideTheUnitOfWork<TResult>(Func<TResult> read)
   {
      var result = default(TResult)!;
      var thread = new Thread(() => result = read());
      using(ExecutionContext.SuppressFlow()) thread.Start();
      thread.Join();
      return result;
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_container != null) await _container.DisposeAsync();
   }

   public class after_a_unit_of_work_adds_a_new_vocab : Given_a_memory_image_state_store
   {
      bool _addHasReturned;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose(participation: handle => handle.ForTevent((IStoredVocabCreated it) => ParticipationLog.Enqueue($"created {it.Question}, add had returned: {_addHasReturned}")),
                 observation: observe => observe.ForTevent((IStoredVocabCreated it) => ObservationLog.Enqueue($"created {it.Question}")));

         InUnitOfWork(taggregates =>
         {
            taggregates.Add(StoredVocab.Create(VocabId, "taberu"));
            _addHasReturned = true;
         });
         await WaitForTheObserversAsync();
      }

      [PCT] public void the_reader_gets_the_vocab() => CommittedVocab(VocabId).Question.Must().Be("taberu");
      [PCT] public void the_participation_handler_ran_once_during_the_add() => ParticipationLog.Must().SequenceEqual(["created taberu, add had returned: False"]);
      [PCT] public void the_observer_observed_the_creation() => ObservationLog.Must().SequenceEqual(["created taberu"]);
      [PCT] public void publishing_on_the_instance_the_reader_gets_throws() => Invoking(() => CommittedVocab(VocabId).ChangeMeaning("to eat")).Must().Throw<Exception>();
   }

   public class after_a_tevent_is_published_on_the_instance_the_reader_gets_of_an_added_vocab : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public after_a_tevent_is_published_on_the_instance_the_reader_gets_of_an_added_vocab()
      {
         Compose();
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
         _thrown = Invoking(() => CommittedVocab(VocabId).ChangeMeaning("to eat")).Must().Throw<Exception>().Which;
      }

      [PCT] public void the_publish_throws_saying_that_the_instance_is_read_only() => _thrown.Message.Must().Contain("is an instance a taggregate store serves to readers, which is read only");
      [PCT] public void the_vocab_the_reader_gets_keeps_the_meaning_it_had() => CommittedVocab(VocabId).Meaning.Must().Be("");
   }

   public class after_a_unit_of_work_changes_the_meaning_of_an_added_vocab_twice : Given_a_memory_image_state_store
   {
      bool _bothDomainCallsHaveReturned;
      readonly StoredVocab _instanceCommittedBefore;
      readonly string _meaningTheReaderGotInsideTheUnitOfWork;
      readonly string _meaningTheReaderGotOutsideTheUnitOfWork;
      string? _meaningTheReaderGotWhenTheUnitOfWorkHadCommitted;

      public after_a_unit_of_work_changes_the_meaning_of_an_added_vocab_twice()
      {
         Compose(participation: handle => handle.ForTevent((IStoredVocabMeaningChanged it, ITaggregateStoreUpdater taggregates) =>
            ParticipationLog.Enqueue($"{it.Meaning}; both domain calls had returned: {_bothDomainCallsHaveReturned}; the copy's meaning: {taggregates.GetForUpdate<StoredVocab>(VocabId).Meaning}")));
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
         _instanceCommittedBefore = CommittedVocab(VocabId);

         string inside = "", outside = "";
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            unitOfWork.OnCommittedSuccessfully(() => _meaningTheReaderGotWhenTheUnitOfWorkHadCommitted = CommittedVocab(VocabId).Meaning);
            var vocab = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId);
            vocab.ChangeMeaning("to eat");
            inside = CommittedVocab(VocabId).Meaning;
            outside = OnAThreadOutsideTheUnitOfWork(() => CommittedVocab(VocabId).Meaning);
            vocab.ChangeMeaning("to eat, to consume");
            _bothDomainCallsHaveReturned = true;
         });
         (_meaningTheReaderGotInsideTheUnitOfWork, _meaningTheReaderGotOutsideTheUnitOfWork) = (inside, outside);
      }

      [PCT] public void the_participation_handler_ran_for_each_change_in_order_as_each_domain_call_published_it() =>
         ParticipationLog.Must().SequenceEqual(["to eat; both domain calls had returned: False; the copy's meaning: to eat",
                                                "to eat, to consume; both domain calls had returned: False; the copy's meaning: to eat, to consume"]);

      [PCT] public void inside_the_unit_of_work_the_reader_got_its_copys_meaning() => _meaningTheReaderGotInsideTheUnitOfWork.Must().Be("to eat");
      [PCT] public void outside_the_unit_of_work_the_reader_got_the_committed_meaning() => _meaningTheReaderGotOutsideTheUnitOfWork.Must().Be("");
      [PCT] public void when_the_unit_of_work_had_committed_the_reader_got_the_new_meaning() => _meaningTheReaderGotWhenTheUnitOfWorkHadCommitted.Must().Be("to eat, to consume");
      [PCT] public void the_reader_now_gets_the_new_meaning() => CommittedVocab(VocabId).Meaning.Must().Be("to eat, to consume");
      [PCT] public void the_reader_now_gets_another_instance() => ReferenceEquals(CommittedVocab(VocabId), _instanceCommittedBefore).Must().BeFalse();
      [PCT] public void the_instance_committed_before_still_has_the_meaning_it_had() => _instanceCommittedBefore.Meaning.Must().Be("");
   }

   public class after_a_unit_of_work_gets_a_vocab_for_update_and_changes_nothing : Given_a_memory_image_state_store
   {
      readonly StoredVocab _instanceCommittedBefore;

      public after_a_unit_of_work_gets_a_vocab_for_update_and_changes_nothing()
      {
         Compose();
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
         _instanceCommittedBefore = CommittedVocab(VocabId);
         InUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId));
      }

      [PCT] public void the_reader_gets_the_instance_committed_before() => ReferenceEquals(CommittedVocab(VocabId), _instanceCommittedBefore).Must().BeTrue();
   }

   public class after_a_unit_of_work_that_changed_a_vocab_throws_before_it_completes : Given_a_memory_image_state_store
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose(participation: handle => handle.ForTevent((IStoredVocabMeaningChanged it) => ParticipationLog.Enqueue(it.Meaning)),
                 observation: observe => observe.ForTevent((IStoredVocabMeaningChanged it) => ObservationLog.Enqueue(it.Meaning)));
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));

         Invoking(() => InUnitOfWork(taggregates =>
                 {
                    taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat");
                    throw new InvalidOperationException("The unit of work fails.");
                 }))
           .Must().Throw<InvalidOperationException>();
         await WaitForTheObserversAsync();
      }

      [PCT] public void the_reader_gets_the_meaning_committed_before() => CommittedVocab(VocabId).Meaning.Must().Be("");
      [PCT] public void the_participation_handler_ran_inside_the_unit_of_work_that_rolled_back() => ParticipationLog.Must().SequenceEqual(["to eat"]);
      [PCT] public void no_observer_observed_the_change() => ObservationLog.Must().BeEmpty();
   }

   public class after_a_participation_handler_changes_another_vocab : Given_a_memory_image_state_store
   {
      readonly EntityId _followingVocabId = new(Guid.NewGuid());

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose(participation: handle => handle.ForTevent((IStoredVocabMeaningChanged it, ITaggregateStoreUpdater taggregates) =>
                 {
                    if(it.TaggregateId == VocabId) taggregates.GetForUpdate<StoredVocab>(_followingVocabId).ChangeMeaning($"follows: {it.Meaning}");
                 }),
                 observation: observe => observe.ForTevent((IStoredVocabMeaningChanged it) => ObservationLog.Enqueue(it.Meaning)));
         InUnitOfWork(taggregates =>
         {
            taggregates.Add(StoredVocab.Create(VocabId, "taberu"));
            taggregates.Add(StoredVocab.Create(_followingVocabId, "kuu"));
         });

         InUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat"));
         await WaitForTheObserversAsync();
      }

      [PCT] public void the_other_vocab_is_changed() => CommittedVocab(_followingVocabId).Meaning.Must().Be("follows: to eat");
      [PCT] public void the_observer_observed_the_cause_before_the_consequence() => ObservationLog.Must().SequenceEqual(["to eat", "follows: to eat"]);
   }

   public class after_a_participation_handler_changes_the_vocab_whose_tevent_it_handles : Given_a_memory_image_state_store
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose(participation: handle => handle
                                         .ForTevent((IStoredVocabMeaningChanged it, ITaggregateStoreUpdater taggregates) =>
                                          {
                                             if(it.Meaning != it.Meaning.Trim()) taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning(it.Meaning.Trim());
                                          })
                                         .ForTevent((IStoredVocabMeaningChanged it) => ParticipationLog.Enqueue(it.Meaning)),
                 observation: observe => observe.ForTevent((IStoredVocabMeaningChanged it) => ObservationLog.Enqueue(it.Meaning)));
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));

         InUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("  to eat  "));
         await WaitForTheObserversAsync();
      }

      [PCT] public void the_vocab_has_the_handlers_meaning() => CommittedVocab(VocabId).Meaning.Must().Be("to eat");
      [PCT] public void a_later_participation_handler_got_both_tevents_in_the_order_published() => ParticipationLog.Must().SequenceEqual(["  to eat  ", "to eat"]);
      [PCT] public void the_observer_observed_both_tevents_in_the_order_published() => ObservationLog.Must().SequenceEqual(["  to eat  ", "to eat"]);
   }

   public class after_code_catches_the_exception_of_a_failing_publish_and_completes_the_unit_of_work : Given_a_memory_image_state_store
   {
      readonly Exception _exception;

      public after_code_catches_the_exception_of_a_failing_publish_and_completes_the_unit_of_work()
      {
         Compose();
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));

         _exception = Invoking(() => InUnitOfWork(taggregates =>
                                {
                                   var vocab = taggregates.GetForUpdate<StoredVocab>(VocabId);
                                   vocab.ChangeMeaning("to eat");
                                   try
                                   {
                                      vocab.ChangeMeaning(StoredVocab.MeaningThatFailsToApply);
                                   }
                                   catch(InvalidOperationException) {}
                                }))
                     .Must().Throw<TransactionAbortedException>().Which;
      }

      [PCT] public void the_unit_of_work_rolls_back_saying_a_publish_failed() => _exception.Message.Must().Contain("A publish failed");
      [PCT] public void the_reader_gets_the_meaning_committed_before() => CommittedVocab(VocabId).Meaning.Must().Be("");
   }

   public class after_a_participation_handler_throws_when_a_vocab_changes_its_meaning : Given_a_memory_image_state_store
   {
      readonly Exception _exception;

      public after_a_participation_handler_throws_when_a_vocab_changes_its_meaning()
      {
         Compose(participation: handle => handle.ForTevent<IStoredVocabMeaningChanged>(TheHandlerFails));
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));

         _exception = Invoking(() => InUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat")))
                     .Must().Throw<InvalidOperationException>().Which;
      }

      ///<summary>A method rather than a lambda: a lambda that only throws fits the asynchronous registration form too, and C# binds it<br/>
      /// to that one, which a taggregate's synchronous publish refuses to run.</summary>
      static void TheHandlerFails(IStoredVocabMeaningChanged _) => throw new InvalidOperationException("The handler fails.");

      [PCT] public void the_domain_call_throws_the_handlers_exception() => _exception.Message.Must().Be("The handler fails.");
      [PCT] public void the_reader_gets_the_meaning_committed_before() => CommittedVocab(VocabId).Meaning.Must().Be("");
   }

   public class after_two_participation_handlers_cause_each_others_tevents_without_end : Given_a_memory_image_state_store
   {
      readonly EntityId _otherVocabId = new(Guid.NewGuid());
      readonly Exception _exception;
      int _changes;

      public after_two_participation_handlers_cause_each_others_tevents_without_end()
      {
         Compose(participation: handle => handle.ForTevent((IStoredVocabMeaningChanged it, ITaggregateStoreUpdater taggregates) =>
            taggregates.GetForUpdate<StoredVocab>(it.TaggregateId == VocabId ? _otherVocabId : VocabId).ChangeMeaning($"change {++_changes}")));
         InUnitOfWork(taggregates =>
         {
            taggregates.Add(StoredVocab.Create(VocabId, "taberu"));
            taggregates.Add(StoredVocab.Create(_otherVocabId, "kuu"));
         });

         _exception = Invoking(() => InUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat")))
                     .Must().Throw<Exception>().Which;
      }

      [PCT] public void the_exception_says_the_tevents_seem_to_cause_each_other_without_end() => _exception.Message.Must().Contain("without end");
      [PCT] public void the_exception_names_the_last_tevent() => _exception.Message.Must().Contain(nameof(StoredVocabMeaningChanged));
      [PCT] public void the_reader_gets_the_meaning_committed_before() => CommittedVocab(VocabId).Meaning.Must().Be("");
   }

   public class after_a_participation_handler_changes_a_new_vocab_while_it_is_added : Given_a_memory_image_state_store
   {
      public after_a_participation_handler_changes_a_new_vocab_while_it_is_added()
      {
         Compose(participation: handle => handle
                   .ForTevent((IStoredVocabCreated it, ITaggregateStoreUpdater taggregates) => taggregates.GetForUpdate<StoredVocab>(it.TaggregateId).ChangeMeaning("to eat"))
                   .ForTevent((IStoredVocabTevent it) => ParticipationLog.Enqueue(it.GetType().Name)));
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
      }

      [PCT] public void the_handler_got_the_vocab_being_added_so_the_reader_gets_its_change() => CommittedVocab(VocabId).Meaning.Must().Be("to eat");
      [PCT] public void the_handlers_received_its_tevents_once_each_in_the_order_published() => ParticipationLog.Must().SequenceEqual([nameof(StoredVocabCreated), nameof(StoredVocabMeaningChanged)]);
   }

   public class after_a_unit_of_work_deletes_a_vocab : Given_a_memory_image_state_store
   {
      readonly bool _theReaderFoundItInsideTheUnitOfWork;
      readonly bool _theReaderFoundItOutsideTheUnitOfWork;

      public after_a_unit_of_work_deletes_a_vocab()
      {
         Compose();
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));

         bool inside = true, outside = false;
         InUnitOfWork(taggregates =>
         {
            taggregates.GetForUpdate<StoredVocab>(VocabId).Delete();
            inside = Reader.TryGet(VocabId, out StoredVocab? _);
            outside = OnAThreadOutsideTheUnitOfWork(() => Reader.TryGet(VocabId, out StoredVocab? _));
         });
         (_theReaderFoundItInsideTheUnitOfWork, _theReaderFoundItOutsideTheUnitOfWork) = (inside, outside);
      }

      [PCT] public void inside_the_unit_of_work_the_reader_found_nothing() => _theReaderFoundItInsideTheUnitOfWork.Must().BeFalse();
      [PCT] public void outside_the_unit_of_work_the_reader_found_the_committed_vocab() => _theReaderFoundItOutsideTheUnitOfWork.Must().BeTrue();
      [PCT] public void the_reader_now_finds_nothing() => Reader.TryGet(VocabId, out StoredVocab? _).Must().BeFalse();
   }

   public class composed_without_JSON_files : Given_a_memory_image_state_store
   {
      public composed_without_JSON_files() => Compose();

      [PCT] public void ITaggregateJsonFiles_is_not_registered() => _registrar!.IsRegistered<ITaggregateJsonFiles>().Must().BeFalse();
   }

   public class when_a_unit_of_work_gets_for_update_a_class_no_store_keeps : Given_a_memory_image_state_store
   {
      readonly Exception _exception;

      public when_a_unit_of_work_gets_for_update_a_class_no_store_keeps()
      {
         Compose(declare: store => store.Taggregate(() => new StoredVocab()));
         _exception = Invoking(() => InUnitOfWork(taggregates => taggregates.GetForUpdate<StoredSentence>(VocabId))).Must().Throw<Exception>().Which;
      }

      [PCT] public void the_exception_names_the_class() => _exception.Message.Must().Contain($"No taggregate store keeps {typeof(StoredSentence).FullName}");
      [PCT] public void the_exception_names_the_classes_the_store_keeps() => _exception.Message.Must().Contain($"the memory image state store: {typeof(StoredVocab).FullName}");
   }

   public class when_the_vocab_class_is_declared_with_a_registration_that_is_a_singleton : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_the_vocab_class_is_declared_with_a_registration_that_is_a_singleton() =>
         _thrown = Invoking(() => Compose(declare: store => store.Taggregate(Singleton.For<StoredVocab>().CreatedBy(() => new StoredVocab())))).Must().Throw<Exception>().Which;

      [PCT] public void the_exception_names_the_class() => _thrown.Message.Must().Contain(typeof(StoredVocab).FullName!);
      [PCT] public void the_exception_says_the_registration_must_be_a_tracked_transient() => _thrown.Message.Must().Contain("the registration must be a TrackedTransient");
   }

   public class when_a_class_that_is_IDisposable_is_declared_with_a_registration : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_a_class_that_is_IDisposable_is_declared_with_a_registration() =>
         _thrown = Invoking(() => Compose(declare: store => store.Taggregate(TrackedTransient.For<DisposableVocab>().CreatedBy(() => new DisposableVocab())))).Must().Throw<Exception>().Which;

      [PCT] public void the_exception_names_the_class() => _thrown.Message.Must().Contain(typeof(DisposableVocab).FullName!);
      [PCT] public void the_exception_says_it_is_IDisposable() => _thrown.Message.Must().Contain("is IDisposable");

      ///<summary>A taggregate class that is <see cref="IDisposable"/>, which a memory image state store refuses to build through the container. It is<br/>
      /// never built: the refusal comes where the store is declared.</summary>
      sealed class DisposableVocab : Taggregate<DisposableVocab, IStoredVocabTevent, StoredVocabTevent, IStoredVocabTevent<IStoredVocabTevent>, StoredVocabTevent<StoredVocabTevent>>,
                                     ISnapshotable<DisposableVocab, StoredVocabSnapshot>, IDisposable
      {
         static readonly TeventRouting<DisposableVocab, IStoredVocabTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IStoredVocabTevent>());

         protected override TeventRouting TeventAppliers => Appliers;

         public void Dispose() {}

         public StoredVocabSnapshot TakeSnapshot() => throw new NotSupportedException();

         public void RestoreFrom(StoredVocabSnapshot snapshot) => throw new NotSupportedException();
      }
   }

   public class when_the_vocab_class_is_declared_with_a_registration_whose_factory_takes_a_scoped_service : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_the_vocab_class_is_declared_with_a_registration_whose_factory_takes_a_scoped_service() =>
         _thrown = Invoking(() => Compose(register: registrar => registrar.Register(Scoped.For<VocabDictionary>().CreatedBy(() => new VocabDictionary()),
                                                                                  Singleton.For<VocabReadings>().CreatedBy(() => new VocabReadings())),
                                          declare: store => store.Taggregate(TrackedTransient.For<StoredVocab>().CreatedBy((VocabDictionary dictionary, VocabReadings readings) => new StoredVocab(dictionary, readings)))))
                  .Must().Throw<Exception>().Which;

      [PCT] public void building_the_container_fails_naming_the_scoped_service() => _thrown.Message.Must().Contain($"takes {typeof(VocabDictionary).FullName}, which is Scoped");
      [PCT] public void the_failure_names_the_vocab_class() => _thrown.Message.Must().Contain($"resolves {typeof(StoredVocab).FullName} from the container's root");
   }

   public class when_the_vocab_class_is_declared_with_a_registration_whose_factory_takes_a_tracked_transient_that_takes_a_scoped_service : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_the_vocab_class_is_declared_with_a_registration_whose_factory_takes_a_tracked_transient_that_takes_a_scoped_service() =>
         _thrown = Invoking(() => Compose(register: registrar => registrar.Register(Scoped.For<VocabDictionary>().CreatedBy(() => new VocabDictionary()),
                                                                                  TrackedTransient.For<VocabReadings>().CreatedBy((VocabDictionary _) => new VocabReadings())),
                                          declare: store => store.Taggregate(TrackedTransient.For<StoredVocab>().CreatedBy((VocabReadings readings) => new StoredVocab(new VocabDictionary(), readings)))))
                  .Must().Throw<Exception>().Which;

      [PCT] public void building_the_container_fails_naming_the_tracked_transient_and_the_scoped_service_it_takes() =>
         _thrown.Message.Must().Contain($"takes {typeof(VocabReadings).FullName}, a TrackedTransient that takes {typeof(VocabDictionary).FullName}, which is Scoped");
      [PCT] public void the_failure_names_the_vocab_class() => _thrown.Message.Must().Contain($"resolves {typeof(StoredVocab).FullName} from the container's root");
   }

   public class when_the_store_is_stored_in_json_files_in_the_folder_a_scoped_service_gives : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_the_store_is_stored_in_json_files_in_the_folder_a_scoped_service_gives() =>
         _thrown = Invoking(() => Compose(register: registrar => registrar.Register(Scoped.For<TheFilesFolder>().CreatedBy(() => new TheFilesFolder())),
                                          declare: store => store.Taggregate(() => new StoredVocab())
                                                                 .StoredInJsonFiles((TheFilesFolder it) => it.Folder, files => files.FolderOf<StoredVocab>("vocab"))))
                  .Must().Throw<Exception>().Which;

      [PCT] public void building_the_container_fails_naming_the_scoped_service() =>
         _thrown.Message.Must().Contain($"resolves {typeof(TheFilesFolder).FullName} from the container's root, which can't resolve a Scoped service, and it is registered as Scoped");

      sealed class TheFilesFolder
      {
         internal DirectoryInfo Folder { get; } = TestProcessDirectory.NotYetCreatedDirectoryIn("compze-state-store-in-files");
      }
   }

   public class when_two_units_of_work_on_two_threads_change_one_vocab : Given_a_memory_image_state_store
   {
      readonly ManualResetEventSlim _theFirstUnitOfWorkHasTheVocab = new();
      string _meaningTheSecondUnitOfWorkGot = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose();
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));

         using var letTheFirstCommit = new ManualResetEventSlim();
         var first = TaskCE.RunOnDedicatedThreadAsync(() => InUnitOfWork(taggregates =>
         {
            var vocab = taggregates.GetForUpdate<StoredVocab>(VocabId);
            _theFirstUnitOfWorkHasTheVocab.Set();
            vocab.ChangeMeaning("first");
            if(!letTheFirstCommit.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("The second unit of work did not begin its get for update.");
         }));
         await _theFirstUnitOfWorkHasTheVocab.AwaitUnlessItsSetterFails(first);

         try
         {
            await Container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
            {
               var waiting = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<StoredVocab>(VocabId);
               waiting.IsCompleted.Must().BeFalse();
               letTheFirstCommit.Set();
               var vocab = await waiting.WaitAsync(TimeSpan.FromSeconds(10));
               _meaningTheSecondUnitOfWorkGot = vocab.Meaning;
               vocab.ChangeMeaning($"{vocab.Meaning}, second");
            });
         }
         finally
         {
            letTheFirstCommit.Set();
            await first;
         }
      }

      [PCT] public void the_second_waited_for_the_first_to_commit() => _meaningTheSecondUnitOfWorkGot.Must().Be("first");
      [PCT] public void both_changes_are_committed_in_order() => CommittedVocab(VocabId).Meaning.Must().Be("first, second");
   }

   ///<summary>References stand for a taggregate, whatever class they were asked for as: code holds them in sets and dictionaries.</summary>
   public class when_one_vocab_is_referred_to_as_a_taggregate_and_then_as_a_vocab : Given_a_memory_image_state_store
   {
      readonly ITaggregateReference<ITaggregate> _asATaggregate;
      readonly ITaggregateReference<StoredVocab> _asAVocab;

      public when_one_vocab_is_referred_to_as_a_taggregate_and_then_as_a_vocab()
      {
         Compose();
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
         _asATaggregate = Reader.Reference<ITaggregate>(VocabId);
         _asAVocab = Reader.Reference<StoredVocab>(VocabId);
      }

      [PCT] public void the_two_references_are_equal() => _asATaggregate.Equals(_asAVocab).Must().BeTrue();
      [PCT] public void the_reference_as_a_vocab_equals_the_reference_as_a_taggregate() => _asAVocab.Equals(_asATaggregate).Must().BeTrue();
      [PCT] public void their_hash_codes_are_equal() => _asATaggregate.GetHashCode().Must().Be(_asAVocab.GetHashCode());
      [PCT] public void a_set_of_references_holds_the_vocab_once() => new HashSet<ITaggregateReference<ITaggregate>> { _asATaggregate, _asAVocab }.Count.Must().Be(1);
      [PCT] public void a_reference_to_another_vocab_is_not_equal() => _asAVocab.Equals(Reader.Reference<StoredVocab>(new EntityId(Guid.NewGuid()))).Must().BeFalse();
   }

   ///<summary>A restore adds entities without their tevents, and only a restore: once the store has restored the copy a unit of work<br/>
   /// gets for update, the copy adds an entity only by publishing its created tevent.</summary>
   public class when_a_unit_of_work_adds_a_card_without_its_tevent_to_a_deck_it_got_for_update : Given_a_memory_image_state_store
   {
      readonly EntityId _deckId = new(Guid.NewGuid());
      readonly int _cardsTheCopyHeld;
      readonly Exception _thrown;

      public when_a_unit_of_work_adds_a_card_without_its_tevent_to_a_deck_it_got_for_update()
      {
         Compose(declare: store => store.Taggregate(StoredDeck.Empty));
         InUnitOfWork(taggregates =>
         {
            var deck = StoredDeck.Create(_deckId);
            deck.AddCard("the first card");
            taggregates.Add(deck);
         });

         var cardsTheCopyHeld = 0;
         _thrown = Invoking(() => InUnitOfWork(taggregates =>
         {
            var copy = taggregates.GetForUpdate<StoredDeck>(_deckId);
            cardsTheCopyHeld = copy.Cards.InCreationOrder.Count;
            copy.AddARestoredCard();
         })).Must().Throw<Exception>().Which;
         _cardsTheCopyHeld = cardsTheCopyHeld;
      }

      [PCT] public void the_copy_was_restored_with_the_decks_card() => _cardsTheCopyHeld.Must().Be(1);
      [PCT] public void the_addition_is_refused_saying_that_only_a_restore_adds_an_entity_without_its_tevent() => _thrown.Message.Must().Contain("is added without its created tevent only while its taggregate is being restored");
      [PCT] public void the_deck_holds_only_its_first_card() => Reader.Get<StoredDeck>(_deckId).Cards.InCreationOrder.Select(it => it.Text).Must().SequenceEqual(["the first card"]);
   }

   ///<summary>A unit of work that finds no vocab to get for update holds that id's lock, so no other unit of work adds one before it<br/>
   /// completes. It adds one itself, as a get-or-create does.</summary>
   public class after_a_unit_of_work_finds_no_vocab_to_get_for_update_and_then_adds_a_new_vocab_with_that_id : Given_a_memory_image_state_store
   {
      public after_a_unit_of_work_finds_no_vocab_to_get_for_update_and_then_adds_a_new_vocab_with_that_id()
      {
         Compose();
         InUnitOfWork(taggregates =>
         {
            taggregates.TryGetForUpdate(VocabId, out StoredVocab? _).Must().BeFalse();
            taggregates.Add(StoredVocab.Create(VocabId, "taberu"));
         });
      }

      [PCT] public void the_reader_gets_the_vocab() => CommittedVocab(VocabId).Question.Must().Be("taberu");
   }

   public class after_a_unit_of_work_tries_twice_to_get_for_update_a_vocab_the_store_does_not_hold : Given_a_memory_image_state_store
   {
      bool _theSecondTryFoundIt = true;

      public after_a_unit_of_work_tries_twice_to_get_for_update_a_vocab_the_store_does_not_hold()
      {
         Compose();
         InUnitOfWork(taggregates =>
         {
            taggregates.TryGetForUpdate(VocabId, out StoredVocab? _);
            _theSecondTryFoundIt = taggregates.TryGetForUpdate(VocabId, out StoredVocab? _);
         });
      }

      [PCT] public void the_second_try_finds_none_either() => _theSecondTryFoundIt.Must().BeFalse();
   }

   ///<summary>A new taggregate is added with the tevents it published from its creation on. A unit of work that added it and rolled back<br/>
   /// took them, so a retry that adds the same instance again would commit a taggregate whose creation no handler or observer heard of.</summary>
   public class when_a_new_vocab_is_added_again_after_the_unit_of_work_that_added_it_rolled_back : Given_a_memory_image_state_store
   {
      readonly Exception _thrownByTheSecondAdd;

      public when_a_new_vocab_is_added_again_after_the_unit_of_work_that_added_it_rolled_back()
      {
         Compose();
         var vocab = StoredVocab.Create(VocabId, "taberu");
         Invoking(() => InUnitOfWork(taggregates =>
         {
            taggregates.Add(vocab);
            throw new InvalidOperationException("The unit of work fails.");
         })).Must().Throw<InvalidOperationException>();

         _thrownByTheSecondAdd = Invoking(() => InUnitOfWork(taggregates => taggregates.Add(vocab))).Must().Throw<Exception>().Which;
      }

      [PCT] public void the_second_add_is_refused_saying_the_vocab_must_be_created_again() => _thrownByTheSecondAdd.Message.Must().Contain("Create it again");
      [PCT] public void the_store_holds_no_such_vocab() => Reader.TryGet(VocabId, out StoredVocab? _).Must().BeFalse();
   }

   ///<summary>A store composed with no storage keeps its taggregates in memory only: there is nothing to reload them from.</summary>
   public class when_a_store_with_no_storage_is_reloaded_from_its_storage : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_a_store_with_no_storage_is_reloaded_from_its_storage()
      {
         Compose();
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
         _thrown = Invoking(() => Container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage()).Must().Throw<Exception>().Which;
      }

      [PCT] public void the_reload_is_refused_saying_the_store_has_no_storage() => _thrown.Message.Must().Contain("has no storage to reload from");
      [PCT] public void the_reader_still_gets_the_vocab() => CommittedVocab(VocabId).Question.Must().Be("taberu");
   }

   ///<summary>A store composed with no storage keeps its taggregates in memory only: there are no files to write anew.</summary>
   public class when_a_store_with_no_storage_is_to_write_every_taggregate_anew : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_a_store_with_no_storage_is_to_write_every_taggregate_anew()
      {
         Compose();
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
         _thrown = Invoking(() => Container.RootResolver.Resolve<IMemoryImageStateStore>().WriteAllToStorage()).Must().Throw<Exception>().Which;
      }

      [PCT] public void it_is_refused_saying_the_store_has_no_storage() => _thrown.Message.Must().Contain("has no storage to write its taggregates to");
      [PCT] public void the_reader_still_gets_the_vocab() => CommittedVocab(VocabId).Question.Must().Be("taberu");
   }

   ///<summary>An index is known by its taggregate class and key type, exactly: one of every taggregate and one of the vocabs, under keys<br/>
   /// of one type, are two indexes, though the vocab index's interface is assignable to the other's.</summary>
   public class when_the_store_has_an_index_of_every_taggregate_and_an_index_of_the_vocabs_by_keys_of_one_type : Given_a_memory_image_state_store
   {
      public when_the_store_has_an_index_of_every_taggregate_and_an_index_of_the_vocabs_by_keys_of_one_type()
      {
         Compose(declare: store => store.Taggregate(() => new StoredVocab())
                                        .Taggregate(() => new StoredSentence())
                                        .Index<ITaggregate, string>(taggregate => [taggregate.GetType().Name])
                                        .Index<StoredVocab, string>(vocab => [vocab.Question]));
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
      }

      [PCT] public void the_index_of_every_taggregate_files_the_vocab_under_its_class() =>
         Container.RootResolver.Resolve<ITaggregateIndex<ITaggregate, string>>().Lookup(nameof(StoredVocab)).Single().Id.Must().Be(VocabId);

      [PCT] public void the_index_of_the_vocabs_files_it_under_its_question() =>
         Container.RootResolver.Resolve<ITaggregateIndex<StoredVocab, string>>().Lookup("taberu").Single().Id.Must().Be(VocabId);
   }

   public class when_the_store_is_declared_with_two_indexes_of_the_vocabs_by_keys_of_one_type : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_the_store_is_declared_with_two_indexes_of_the_vocabs_by_keys_of_one_type() =>
         _thrown = Invoking(() => Compose(declare: store => store.Taggregate(() => new StoredVocab())
                                                                 .Index<StoredVocab, string>(vocab => [vocab.Question])
                                                                 .Index<StoredVocab, string>(vocab => [vocab.Meaning])))
                  .Must().Throw<Exception>().Which;

      [PCT] public void composing_fails_saying_that_each_index_needs_a_key_type_of_its_own() => _thrown.Message.Must().Contain("Give each index a key type of its own");
   }

   public class when_measuring : Given_a_memory_image_state_store
   {
      const int Iterations = 20_000;

      [PCT] public void what_an_edit_costs()
      {
         var reportFile = Environment.GetEnvironmentVariable("TAGGREGATE_STORE_MEASUREMENT_FILE");
         if(reportFile == null) return;

         Compose(participation: handle => handle.ForTevent((IStoredVocabMeaningChanged _) => {}));
         InUnitOfWork(taggregates => taggregates.Add(StoredVocab.Create(VocabId, "taberu")));
         var committed = CommittedVocab(VocabId);

         var report = new List<string>
         {
            Measure("an empty unit of work", _ => Container.ScopeFactory.ExecuteUnitOfWork(_ => {})),
            Measure("a unit of work that gets one vocab for update and changes it", iteration => InUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning(iteration.ToString(CultureInfo.InvariantCulture)))),
            Measure("copying a vocab through its snapshot", _ => new StoredVocab().RestoreFrom(committed.TakeSnapshot())),
            Measure("a new vocab, created by its creation tevent", _ => StoredVocab.Create(new EntityId(Guid.NewGuid()), "taberu"))
         };
         File.AppendAllLines(reportFile, report);
      }

      static string Measure(string what, Action<int> operation)
      {
         for(var iteration = 0; iteration < Iterations / 10; iteration++) operation(iteration);
         var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
         var stopwatch = Stopwatch.StartNew();
         for(var iteration = 0; iteration < Iterations; iteration++) operation(iteration);
         stopwatch.Stop();
         var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
         return $"{what}: {stopwatch.Elapsed.TotalMicroseconds / Iterations:F2} µs and {allocated / Iterations:N0} B allocated, each, over {Iterations:N0}";
      }
   }
}
