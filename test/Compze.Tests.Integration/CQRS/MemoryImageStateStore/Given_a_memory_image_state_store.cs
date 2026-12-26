using Compze.Threading.Tasks;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Teventive;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store holding vocab and sentences in memory, with a LocalTessagingEngine dispatching what they publish.</summary>
public class Given_a_memory_image_state_store : UniversalTestBase
{
   IDependencyInjectionContainer? _container;
   IComponentRegistrar? _registrar;
   IDependencyInjectionContainer Container => _container!;
   EntityId VocabId { get; } = new(Guid.NewGuid());
   ConcurrentQueue<string> ParticipationLog { get; } = new();
   ConcurrentQueue<string> ObservationLog { get; } = new();

   void Compose(Action<IBestEffortTeventHandlerRegistrar>? participation = null, Action<ITeventObservationRegistrar>? observation = null, Action<ITaggregateClassesBuilder>? declare = null, Action<IComponentRegistrar>? register = null)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      _registrar = builder.Registrar;
      builder.Registrar.RequireIntegrationTestTypeMappings();
      register?.Invoke(builder.Registrar);
      builder.Registrar.MemoryImageStateStore(store => store.HoldInMemoryOnly(declare ?? (memory => memory.Taggregate(dependencies => new StoredVocab(dependencies)).Taggregate(dependencies => new StoredSentence(dependencies)))));
      builder.Registrar.LocalTessagingEngine(engine =>
      {
         if(participation != null) engine.RegisterTessageBusHandlers(handle => participation(handle.BestEffortTevents));
         if(observation != null) engine.ObserveTevents(observation);
      });
      _container = builder.Build();
   }

   void RunInUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   ITaggregateStoreReader Reader => Container.RootResolver.Resolve<ITaggregateStoreReader>();

   StoredVocab GetCommittedVocab(EntityId id) => Reader.Get<StoredVocab>(id);

   async Task AwaitObserversAsync() => await Container.RootResolver.Resolve<ILocalTessagingEngine>().AwaitNoTessagesInFlightAsync();

   ///<summary>Runs <paramref name="read"/> on a thread of its own, with no ambient transaction flowing to it. Not a task: waiting<br/>
   /// for a task that hasn't started may run it inline, on the waiting thread, inside the transaction.</summary>
   static TResult ReadOnSeparateThreadOutsideUnitOfWork<TResult>(Func<TResult> read)
   {
      var result = default(TResult)!;
      var thread = new Thread(() => result = read());
      using(ExecutionContext.SuppressFlow()) thread.Start();
      thread.Join();
      return result;
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_container != null) await _container.StopEngineAndDisposeAsync();
   }

   public class after_a_unit_of_work_adds_a_new_vocab : Given_a_memory_image_state_store
   {
      bool _hasAddReturned;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose(participation: handle => handle.ForTevent((IStoredVocabTevent.Created it) => ParticipationLog.Enqueue($"created {it.Question}, add had returned: {_hasAddReturned}")),
                 observation: observe => observe.ForTevent((IStoredVocabTevent.Created it) => ObservationLog.Enqueue($"created {it.Question}")));

         RunInUnitOfWork(taggregates =>
         {
            StoredVocab.Create(taggregates, VocabId, "taberu");
            _hasAddReturned = true;
         });
         await AwaitObserversAsync();
      }

      [PCT] public void the_reader_gets_the_vocab() => GetCommittedVocab(VocabId).Question.Must().Be("taberu");
      [PCT] public void the_participation_handler_ran_once_during_the_add() => ParticipationLog.Must().SequenceEqual(["created taberu, add had returned: False"]);
      [PCT] public void the_observer_observed_the_creation() => ObservationLog.Must().SequenceEqual(["created taberu"]);
      [PCT] public void publishing_on_the_instance_the_reader_gets_throws() => Invoking(() => GetCommittedVocab(VocabId).ChangeMeaning("to eat")).Must().Throw<Exception>();
   }

   public class after_a_tevent_is_published_on_the_instance_the_reader_gets_of_an_added_vocab : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public after_a_tevent_is_published_on_the_instance_the_reader_gets_of_an_added_vocab()
      {
         Compose();
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         _thrown = Invoking(() => GetCommittedVocab(VocabId).ChangeMeaning("to eat")).Must().Throw<Exception>().Which;
      }

      [PCT] public void the_publish_throws_saying_that_the_instance_is_read_only() => _thrown.Message.Must().Contain("is an instance a taggregate store serves to readers, which is read only");
      [PCT] public void the_vocab_the_reader_gets_retains_the_meaning_it_had() => GetCommittedVocab(VocabId).Meaning.Must().Be("");
   }

   public class after_a_unit_of_work_changes_the_meaning_of_an_added_vocab_twice : Given_a_memory_image_state_store
   {
      bool _haveBothDomainCallsReturned;
      readonly StoredVocab _previousCommittedInstance;
      readonly string _meaningReadInsideUnitOfWork;
      readonly string _meaningReadOutsideUnitOfWork;
      string? _meaningReadAfterCommit;

      public after_a_unit_of_work_changes_the_meaning_of_an_added_vocab_twice()
      {
         Compose(participation: handle => handle.ForTevent((IStoredVocabTevent.MeaningChanged it, ITaggregateStoreUpdater taggregates) =>
            ParticipationLog.Enqueue($"{it.Meaning}; both domain calls had returned: {_haveBothDomainCallsReturned}; the copy's meaning: {taggregates.GetForUpdate<StoredVocab>(VocabId).Meaning}")));
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         _previousCommittedInstance = GetCommittedVocab(VocabId);

         string inside = "", outside = "";
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            unitOfWork.OnCommittedSuccessfully(() => _meaningReadAfterCommit = GetCommittedVocab(VocabId).Meaning);
            var vocab = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId);
            vocab.ChangeMeaning("to eat");
            inside = GetCommittedVocab(VocabId).Meaning;
            outside = ReadOnSeparateThreadOutsideUnitOfWork(() => GetCommittedVocab(VocabId).Meaning);
            vocab.ChangeMeaning("to eat, to consume");
            _haveBothDomainCallsReturned = true;
         });
         (_meaningReadInsideUnitOfWork, _meaningReadOutsideUnitOfWork) = (inside, outside);
      }

      [PCT] public void the_participation_handler_ran_for_each_change_in_order_as_each_domain_call_published_it() =>
         ParticipationLog.Must().SequenceEqual(["to eat; both domain calls had returned: False; the copy's meaning: to eat",
                                                "to eat, to consume; both domain calls had returned: False; the copy's meaning: to eat, to consume"]);

      [PCT] public void inside_the_unit_of_work_the_reader_got_its_copys_meaning() => _meaningReadInsideUnitOfWork.Must().Be("to eat");
      [PCT] public void outside_the_unit_of_work_the_reader_got_the_committed_meaning() => _meaningReadOutsideUnitOfWork.Must().Be("");
      [PCT] public void when_the_unit_of_work_had_committed_the_reader_got_the_new_meaning() => _meaningReadAfterCommit.Must().Be("to eat, to consume");
      [PCT] public void the_reader_now_gets_the_new_meaning() => GetCommittedVocab(VocabId).Meaning.Must().Be("to eat, to consume");
      [PCT] public void the_reader_now_gets_another_instance() => ReferenceEquals(GetCommittedVocab(VocabId), _previousCommittedInstance).Must().BeFalse();
      [PCT] public void the_instance_committed_before_still_has_the_meaning_it_had() => _previousCommittedInstance.Meaning.Must().Be("");
   }

   public class after_a_unit_of_work_gets_a_vocab_for_update_and_changes_nothing : Given_a_memory_image_state_store
   {
      readonly StoredVocab _previousCommittedInstance;

      public after_a_unit_of_work_gets_a_vocab_for_update_and_changes_nothing()
      {
         Compose();
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         _previousCommittedInstance = GetCommittedVocab(VocabId);
         RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId));
      }

      [PCT] public void the_reader_gets_the_instance_committed_before() => ReferenceEquals(GetCommittedVocab(VocabId), _previousCommittedInstance).Must().BeTrue();
   }

   public class after_a_unit_of_work_that_changed_a_vocab_throws_before_it_completes : Given_a_memory_image_state_store
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose(participation: handle => handle.ForTevent((IStoredVocabTevent.MeaningChanged it) => ParticipationLog.Enqueue(it.Meaning)),
                 observation: observe => observe.ForTevent((IStoredVocabTevent.MeaningChanged it) => ObservationLog.Enqueue(it.Meaning)));
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));

         Invoking(() => RunInUnitOfWork(taggregates =>
                 {
                    taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat");
                    throw new InvalidOperationException("The unit of work fails.");
                 }))
           .Must().Throw<InvalidOperationException>();
         await AwaitObserversAsync();
      }

      [PCT] public void the_reader_gets_the_meaning_committed_before() => GetCommittedVocab(VocabId).Meaning.Must().Be("");
      [PCT] public void the_participation_handler_ran_inside_the_unit_of_work_that_rolled_back() => ParticipationLog.Must().SequenceEqual(["to eat"]);
      [PCT] public void no_observer_observed_the_change() => ObservationLog.Must().BeEmpty();
   }

   public class after_a_participation_handler_changes_another_vocab : Given_a_memory_image_state_store
   {
      readonly EntityId _followingVocabId = new(Guid.NewGuid());

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose(participation: handle => handle.ForTevent((IStoredVocabTevent.MeaningChanged it, ITaggregateStoreUpdater taggregates) =>
                 {
                    if(it.TaggregateId == VocabId) taggregates.GetForUpdate<StoredVocab>(_followingVocabId).ChangeMeaning($"follows: {it.Meaning}");
                 }),
                 observation: observe => observe.ForTevent((IStoredVocabTevent.MeaningChanged it) => ObservationLog.Enqueue(it.Meaning)));
         RunInUnitOfWork(taggregates =>
         {
            StoredVocab.Create(taggregates, VocabId, "taberu");
            StoredVocab.Create(taggregates, _followingVocabId, "kuu");
         });

         RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat"));
         await AwaitObserversAsync();
      }

      [PCT] public void the_other_vocab_is_changed() => GetCommittedVocab(_followingVocabId).Meaning.Must().Be("follows: to eat");
      [PCT] public void the_observer_observed_the_cause_before_the_consequence() => ObservationLog.Must().SequenceEqual(["to eat", "follows: to eat"]);
   }

   public class after_a_participation_handler_changes_the_vocab_whose_tevent_it_handles : Given_a_memory_image_state_store
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose(participation: handle => handle
                                         .ForTevent((IStoredVocabTevent.MeaningChanged it, ITaggregateStoreUpdater taggregates) =>
                                          {
                                             if(it.Meaning != it.Meaning.Trim()) taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning(it.Meaning.Trim());
                                          })
                                         .ForTevent((IStoredVocabTevent.MeaningChanged it) => ParticipationLog.Enqueue(it.Meaning)),
                 observation: observe => observe.ForTevent((IStoredVocabTevent.MeaningChanged it) => ObservationLog.Enqueue(it.Meaning)));
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));

         RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("  to eat  "));
         await AwaitObserversAsync();
      }

      [PCT] public void the_vocab_has_the_handlers_meaning() => GetCommittedVocab(VocabId).Meaning.Must().Be("to eat");
      [PCT] public void a_later_participation_handler_got_both_tevents_in_the_order_published() => ParticipationLog.Must().SequenceEqual(["  to eat  ", "to eat"]);
      [PCT] public void the_observer_observed_both_tevents_in_the_order_published() => ObservationLog.Must().SequenceEqual(["  to eat  ", "to eat"]);
   }

   public class after_code_catches_the_exception_of_a_failing_publish_and_completes_the_unit_of_work : Given_a_memory_image_state_store
   {
      readonly Exception _exception;

      public after_code_catches_the_exception_of_a_failing_publish_and_completes_the_unit_of_work()
      {
         Compose();
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));

         _exception = Invoking(() => RunInUnitOfWork(taggregates =>
                                {
                                   var vocab = taggregates.GetForUpdate<StoredVocab>(VocabId);
                                   vocab.ChangeMeaning("to eat");
                                   try
                                   {
                                      vocab.ChangeMeaning(StoredVocab.MeaningTriggeringApplierFailure);
                                   }
                                   catch(InvalidOperationException) {}
                                }))
                     .Must().Throw<TransactionAbortedException>().Which;
      }

      [PCT] public void the_unit_of_work_rolls_back_saying_a_publish_failed() => _exception.Message.Must().Contain("A publish failed");
      [PCT] public void the_reader_gets_the_meaning_committed_before() => GetCommittedVocab(VocabId).Meaning.Must().Be("");
   }

   public class after_a_participation_handler_throws_when_a_vocab_changes_its_meaning : Given_a_memory_image_state_store
   {
      readonly Exception _exception;

      public after_a_participation_handler_throws_when_a_vocab_changes_its_meaning()
      {
         Compose(participation: handle => handle.ForTevent<IStoredVocabTevent.MeaningChanged>(ThrowHandlerException));
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));

         _exception = Invoking(() => RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat")))
                     .Must().Throw<InvalidOperationException>().Which;
      }

      ///<summary>A method rather than a lambda: a lambda that only throws fits the asynchronous registration form too, and C# binds it<br/>
      /// to that one, which a synchronous publish rejects.</summary>
      static void ThrowHandlerException(IStoredVocabTevent.MeaningChanged _) => throw new InvalidOperationException("The handler fails.");

      [PCT] public void the_domain_call_throws_the_handlers_exception() => _exception.Message.Must().Be("The handler fails.");
      [PCT] public void the_reader_gets_the_meaning_committed_before() => GetCommittedVocab(VocabId).Meaning.Must().Be("");
   }

   public class after_two_participation_handlers_cause_each_others_tevents_without_end : Given_a_memory_image_state_store
   {
      readonly EntityId _otherVocabId = new(Guid.NewGuid());
      readonly Exception _exception;
      int _changes;

      public after_two_participation_handlers_cause_each_others_tevents_without_end()
      {
         Compose(participation: handle => handle.ForTevent((IStoredVocabTevent.MeaningChanged it, ITaggregateStoreUpdater taggregates) =>
            taggregates.GetForUpdate<StoredVocab>(it.TaggregateId == VocabId ? _otherVocabId : VocabId).ChangeMeaning($"change {++_changes}")));
         RunInUnitOfWork(taggregates =>
         {
            StoredVocab.Create(taggregates, VocabId, "taberu");
            StoredVocab.Create(taggregates, _otherVocabId, "kuu");
         });

         _exception = Invoking(() => RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat")))
                     .Must().Throw<Exception>().Which;
      }

      [PCT] public void the_exception_says_the_tevents_seem_to_cause_each_other_without_end() => _exception.Message.Must().Contain("without end");
      [PCT] public void the_exception_names_the_last_tevent() => _exception.Message.Must().Contain(nameof(StoredVocabMeaningChanged));
      [PCT] public void the_reader_gets_the_meaning_committed_before() => GetCommittedVocab(VocabId).Meaning.Must().Be("");
   }

   public class after_a_participation_handler_changes_a_new_vocab_while_it_is_added : Given_a_memory_image_state_store
   {
      public after_a_participation_handler_changes_a_new_vocab_while_it_is_added()
      {
         Compose(participation: handle => handle
                   .ForTevent((IStoredVocabTevent.Created it, ITaggregateStoreUpdater taggregates) => taggregates.GetForUpdate<StoredVocab>(it.TaggregateId).ChangeMeaning("to eat"))
                   .ForTevent((IStoredVocabTevent it) => ParticipationLog.Enqueue(it.GetType().Name)));
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
      }

      [PCT] public void the_handler_got_the_vocab_being_added_so_the_reader_gets_its_change() => GetCommittedVocab(VocabId).Meaning.Must().Be("to eat");
      [PCT] public void the_handlers_received_its_tevents_once_each_in_the_order_published() => ParticipationLog.Must().SequenceEqual([nameof(StoredVocabCreated), nameof(StoredVocabMeaningChanged)]);
   }

   public class after_a_unit_of_work_deletes_a_vocab : Given_a_memory_image_state_store
   {
      readonly bool _isFoundInsideUnitOfWork;
      readonly bool _isFoundOutsideUnitOfWork;

      public after_a_unit_of_work_deletes_a_vocab()
      {
         Compose();
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));

         bool inside = true, outside = false;
         RunInUnitOfWork(taggregates =>
         {
            taggregates.GetForUpdate<StoredVocab>(VocabId).Delete();
            inside = Reader.TryGet(VocabId, out StoredVocab? _);
            outside = ReadOnSeparateThreadOutsideUnitOfWork(() => Reader.TryGet(VocabId, out StoredVocab? _));
         });
         (_isFoundInsideUnitOfWork, _isFoundOutsideUnitOfWork) = (inside, outside);
      }

      [PCT] public void inside_the_unit_of_work_the_reader_found_nothing() => _isFoundInsideUnitOfWork.Must().BeFalse();
      [PCT] public void outside_the_unit_of_work_the_reader_found_the_committed_vocab() => _isFoundOutsideUnitOfWork.Must().BeTrue();
      [PCT] public void the_reader_now_finds_nothing() => Reader.TryGet(VocabId, out StoredVocab? _).Must().BeFalse();
   }

   public class composed_without_JSON_files : Given_a_memory_image_state_store
   {
      public composed_without_JSON_files() => Compose();

      [PCT] public void ITaggregateJsonFiles_is_not_registered() => _registrar!.IsRegistered<ITaggregateJsonFiles>().Must().BeFalse();
   }

   public class when_a_unit_of_work_gets_for_update_a_class_no_store_persists : Given_a_memory_image_state_store
   {
      readonly Exception _exception;

      public when_a_unit_of_work_gets_for_update_a_class_no_store_persists()
      {
         Compose(declare: store => store.Taggregate(dependencies => new StoredVocab(dependencies)));
         _exception = Invoking(() => RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredSentence>(VocabId))).Must().Throw<Exception>().Which;
      }

      [PCT] public void the_exception_names_the_class() => _exception.Message.Must().Contain($"No taggregate store persists {typeof(StoredSentence).FullName}");
      [PCT] public void the_exception_names_the_classes_the_store_persists() => _exception.Message.Must().Contain($"the memory image state store: {typeof(StoredVocab).FullName}");
   }

   public class when_the_vocab_class_is_declared_with_a_registration_that_is_a_singleton : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_the_vocab_class_is_declared_with_a_registration_that_is_a_singleton() =>
         _thrown = Invoking(() => Compose(declare: store => store.Taggregate(Singleton.For<StoredVocab>().CreatedBy((TaggregateDependencies dependencies) => new StoredVocab(dependencies))))).Must().Throw<Exception>().Which;

      [PCT] public void the_exception_names_the_class() => _thrown.Message.Must().Contain(typeof(StoredVocab).FullName!);
      [PCT] public void the_exception_says_the_registration_must_be_a_tracked_transient() => _thrown.Message.Must().Contain("the registration must be a TrackedTransient");
   }

   public class when_a_class_that_is_IDisposable_is_declared_with_a_registration : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_a_class_that_is_IDisposable_is_declared_with_a_registration() =>
         _thrown = Invoking(() => Compose(declare: store => store.Taggregate(TrackedTransient.For<DisposableVocab>().CreatedBy((TaggregateDependencies dependencies) => new DisposableVocab(dependencies))))).Must().Throw<Exception>().Which;

      [PCT] public void the_exception_names_the_class() => _thrown.Message.Must().Contain(typeof(DisposableVocab).FullName!);
      [PCT] public void the_exception_says_it_is_IDisposable() => _thrown.Message.Must().Contain("is IDisposable");

      ///<summary>A taggregate class that is <see cref="IDisposable"/>, which a memory image state store rejects for container construction. It is<br/>
      /// never built: the rejection occurs where the store is declared.</summary>
      sealed class DisposableVocab : Taggregate<DisposableVocab, IStoredVocabTevent, StoredVocabTevent, IStoredVocabTevent<IStoredVocabTevent>, StoredVocabTevent<StoredVocabTevent>>,
                                     ISnapshotable<DisposableVocab, StoredVocabSnapshot>, IDisposable
      {
         public DisposableVocab(TaggregateDependencies dependencies) : base(dependencies) {}

         static readonly TeventRouting<DisposableVocab, IStoredVocabTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IStoredVocabTevent>());

         protected override TeventRouting TeventAppliers => Appliers;

         public void Dispose() {}

         public StoredVocabSnapshot TakeSnapshot() => throw new NotSupportedException();

         public void RestoreFrom(StoredVocabSnapshot snapshot) => throw new NotSupportedException();
      }
   }

   public class when_a_class_that_is_only_IAsyncDisposable_is_declared_with_a_registration : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_a_class_that_is_only_IAsyncDisposable_is_declared_with_a_registration() =>
         _thrown = Invoking(() => Compose(declare: store => store.Taggregate(TrackedTransient.For<AsyncDisposableVocab>().CreatedBy((TaggregateDependencies dependencies) => new AsyncDisposableVocab(dependencies))))).Must().Throw<Exception>().Which;

      [PCT] public void the_exception_names_the_class_and_says_it_is_IAsyncDisposable() => _thrown.Message.Must().Contain($"{typeof(AsyncDisposableVocab).FullName} is IAsyncDisposable");

      ///<summary>A taggregate class that is only <see cref="IAsyncDisposable"/>. It is never built: the store rejects it where it is declared.</summary>
      sealed class AsyncDisposableVocab : Taggregate<AsyncDisposableVocab, IStoredVocabTevent, StoredVocabTevent, IStoredVocabTevent<IStoredVocabTevent>, StoredVocabTevent<StoredVocabTevent>>,
                                          ISnapshotable<AsyncDisposableVocab, StoredVocabSnapshot>, IAsyncDisposable
      {
         public AsyncDisposableVocab(TaggregateDependencies dependencies) : base(dependencies) {}

         static readonly TeventRouting<AsyncDisposableVocab, IStoredVocabTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IStoredVocabTevent>());

         protected override TeventRouting TeventAppliers => Appliers;

         public ValueTask DisposeAsync() => ValueTask.CompletedTask;

         public StoredVocabSnapshot TakeSnapshot() => throw new NotSupportedException();

         public void RestoreFrom(StoredVocabSnapshot snapshot) => throw new NotSupportedException();
      }
   }

   public class when_two_units_of_work_on_two_threads_change_one_vocab : Given_a_memory_image_state_store
   {
      readonly ManualResetEventSlim _firstVocabLockAcquired = new();
      string _secondUnitOfWorkMeaning = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Compose();
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));

         using var firstCommitPermission = new ManualResetEventSlim();
         var first = Task.RunOnDedicatedThreadAsync(() => RunInUnitOfWork(taggregates =>
         {
            var vocab = taggregates.GetForUpdate<StoredVocab>(VocabId);
            _firstVocabLockAcquired.Set();
            vocab.ChangeMeaning("first");
            if(!firstCommitPermission.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("The second unit of work did not start its get for update.");
         }));
         await _firstVocabLockAcquired.AwaitSignalOrPropagateFailureAsync(first);

         try
         {
            await Container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
            {
               var waiting = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<StoredVocab>(VocabId);
               waiting.IsCompleted.Must().BeFalse();
               firstCommitPermission.Set();
               var vocab = await waiting.WaitAsync(TimeSpan.FromSeconds(10));
               _secondUnitOfWorkMeaning = vocab.Meaning;
               vocab.ChangeMeaning($"{vocab.Meaning}, second");
            });
         }
         finally
         {
            firstCommitPermission.Set();
            await first;
         }
      }

      [PCT] public void the_second_waited_for_the_first_to_commit() => _secondUnitOfWorkMeaning.Must().Be("first");
      [PCT] public void both_changes_are_committed_in_order() => GetCommittedVocab(VocabId).Meaning.Must().Be("first, second");
   }

   ///<summary>References stand for a taggregate, regardless of the requested class: code holds them in sets and dictionaries.</summary>
   public class when_one_vocab_is_referred_to_as_a_taggregate_and_then_as_a_vocab : Given_a_memory_image_state_store
   {
      readonly ITaggregateReference<ITaggregate> _taggregateReference;
      readonly ITaggregateReference<StoredVocab> _vocabReference;

      public when_one_vocab_is_referred_to_as_a_taggregate_and_then_as_a_vocab()
      {
         Compose();
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         _taggregateReference = Reader.GetReference<ITaggregate>(VocabId);
         _vocabReference = Reader.GetReference<StoredVocab>(VocabId);
      }

      [PCT] public void the_two_references_are_equal() => _taggregateReference.Equals(_vocabReference).Must().BeTrue();
      [PCT] public void the_reference_as_a_vocab_equals_the_reference_as_a_taggregate() => _vocabReference.Equals(_taggregateReference).Must().BeTrue();
      [PCT] public void their_hash_codes_are_equal() => _taggregateReference.GetHashCode().Must().Be(_vocabReference.GetHashCode());
      [PCT] public void a_set_of_references_holds_the_vocab_once() => new HashSet<ITaggregateReference<ITaggregate>> { _taggregateReference, _vocabReference }.Count.Must().Be(1);
      [PCT] public void a_reference_to_another_vocab_is_not_equal() => _vocabReference.Equals(Reader.GetReference<StoredVocab>(new EntityId(Guid.NewGuid()))).Must().BeFalse();
   }

   ///<summary>A restore adds entities without their tevents, and only a restore: once the store has restored the copy a unit of work<br/>
   /// gets for update, the copy adds an entity only by publishing its created tevent.</summary>
   public class when_a_unit_of_work_adds_a_card_without_its_tevent_to_a_deck_it_got_for_update : Given_a_memory_image_state_store
   {
      readonly EntityId _deckId = new(Guid.NewGuid());
      readonly int _copyCardCount;
      readonly Exception _thrown;

      public when_a_unit_of_work_adds_a_card_without_its_tevent_to_a_deck_it_got_for_update()
      {
         Compose(declare: store => store.Taggregate(StoredDeck.Empty));
         RunInUnitOfWork(taggregates =>
         {
            var deck = StoredDeck.Create(taggregates, _deckId);
            deck.AddCard("the first card");
         });

         var copyCardCount = 0;
         _thrown = Invoking(() => RunInUnitOfWork(taggregates =>
         {
            var copy = taggregates.GetForUpdate<StoredDeck>(_deckId);
            copyCardCount = copy.Cards.InCreationOrder.Count;
            copy.AddRestoredCard();
         })).Must().Throw<Exception>().Which;
         _copyCardCount = copyCardCount;
      }

      [PCT] public void the_copy_was_restored_with_the_decks_card() => _copyCardCount.Must().Be(1);
      [PCT] public void the_addition_is_rejected_saying_that_only_a_restore_adds_an_entity_without_its_tevent() => _thrown.Message.Must().Contain("is added without its created tevent only while its taggregate is being restored");
      [PCT] public void the_deck_holds_only_its_first_card() => Reader.Get<StoredDeck>(_deckId).Cards.InCreationOrder.Select(it => it.Text).Must().SequenceEqual(["the first card"]);
   }

   ///<summary>A unit of work that finds no vocab to get for update holds that id's lock, so no other unit of work adds one before it<br/>
   /// completes. It adds one itself, as a get-or-create does.</summary>
   public class after_a_unit_of_work_finds_no_vocab_to_get_for_update_and_then_adds_a_new_vocab_with_that_id : Given_a_memory_image_state_store
   {
      public after_a_unit_of_work_finds_no_vocab_to_get_for_update_and_then_adds_a_new_vocab_with_that_id()
      {
         Compose();
         RunInUnitOfWork(taggregates =>
         {
            taggregates.TryGetForUpdate(VocabId, out StoredVocab? _).Must().BeFalse();
            StoredVocab.Create(taggregates, VocabId, "taberu");
         });
      }

      [PCT] public void the_reader_gets_the_vocab() => GetCommittedVocab(VocabId).Question.Must().Be("taberu");
   }

   public class after_a_unit_of_work_tries_twice_to_get_for_update_a_vocab_the_store_does_not_hold : Given_a_memory_image_state_store
   {
      bool _isFoundOnSecondAttempt = true;

      public after_a_unit_of_work_tries_twice_to_get_for_update_a_vocab_the_store_does_not_hold()
      {
         Compose();
         RunInUnitOfWork(taggregates =>
         {
            taggregates.TryGetForUpdate(VocabId, out StoredVocab? _);
            _isFoundOnSecondAttempt = taggregates.TryGetForUpdate(VocabId, out StoredVocab? _);
         });
      }

      [PCT] public void the_second_attempt_finds_none_either() => _isFoundOnSecondAttempt.Must().BeFalse();
   }

   ///<summary>A store composed with no storage holds its taggregates in memory only: there is nothing to reload them from.</summary>
   public class when_a_store_with_no_storage_is_reloaded_from_its_storage : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_a_store_with_no_storage_is_reloaded_from_its_storage()
      {
         Compose();
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         _thrown = Invoking(() => Container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage()).Must().Throw<Exception>().Which;
      }

      [PCT] public void the_reload_is_rejected_saying_the_store_has_no_storage() => _thrown.Message.Must().Contain("has no storage to reload from");
      [PCT] public void the_reader_still_gets_the_vocab() => GetCommittedVocab(VocabId).Question.Must().Be("taberu");
   }

   ///<summary>A store composed with no storage holds its taggregates in memory only: there are no files to write anew.</summary>
   public class when_a_store_with_no_storage_is_to_write_every_taggregate_anew : Given_a_memory_image_state_store
   {
      readonly Exception _thrown;

      public when_a_store_with_no_storage_is_to_write_every_taggregate_anew()
      {
         Compose();
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         _thrown = Invoking(() => Container.RootResolver.Resolve<IMemoryImageStateStore>().WriteAllToStorage()).Must().Throw<Exception>().Which;
      }

      [PCT] public void it_is_rejected_saying_the_store_has_no_storage() => _thrown.Message.Must().Contain("has no storage to write its taggregates to");
      [PCT] public void the_reader_still_gets_the_vocab() => GetCommittedVocab(VocabId).Question.Must().Be("taberu");
   }

   ///<summary>An index is known by its taggregate class and key type, exactly: one of every taggregate and one of the vocabs, under keys<br/>
   /// of one type, are two indexes, though the vocab index's interface is assignable to the other's.</summary>
   public class when_the_store_has_an_index_of_every_taggregate_and_an_index_of_the_vocabs_by_keys_of_one_type : Given_a_memory_image_state_store
   {
      public when_the_store_has_an_index_of_every_taggregate_and_an_index_of_the_vocabs_by_keys_of_one_type()
      {
         Compose(declare: store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                        .Taggregate(dependencies => new StoredSentence(dependencies))
                                        .Index<ITaggregate, string>(taggregate => [taggregate.GetType().Name])
                                        .Index<StoredVocab, string>(vocab => [vocab.Question]));
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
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
         _thrown = Invoking(() => Compose(declare: store => store.Taggregate(dependencies => new StoredVocab(dependencies))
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

         Compose(participation: handle => handle.ForTevent((IStoredVocabTevent.MeaningChanged _) => {}));
         RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         var committed = GetCommittedVocab(VocabId);
         var instantiator = Container.RootResolver.Resolve<ITaggregateInstantiator>();

         var report = new List<string>
         {
            Measure("an empty unit of work", _ => Container.ScopeFactory.ExecuteUnitOfWork(_ => {})),
            Measure("a unit of work that gets one vocab for update and changes it", iteration => RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning(iteration.ToString(CultureInfo.InvariantCulture)))),
            Measure("copying a vocab through its snapshot", _ => instantiator.Create<StoredVocab>().RestoreFrom(committed.TakeSnapshot())),
            Measure("a new vocab, created by its creation tevent", _ => instantiator.Create<StoredVocab>().PublishCreated(new EntityId(Guid.NewGuid()), "taberu"))
         };
         File.AppendAllLines(reportFile, report);
      }

      static string Measure(string operationDescription, Action<int> operation)
      {
         for(var iteration = 0; iteration < Iterations / 10; iteration++) operation(iteration);
         var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
         var stopwatch = Stopwatch.StartNew();
         for(var iteration = 0; iteration < Iterations; iteration++) operation(iteration);
         stopwatch.Stop();
         var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
         return $"{operationDescription}: {stopwatch.Elapsed.TotalMicroseconds / Iterations:F2} µs and {allocated / Iterations:N0} B allocated, each, over {Iterations:N0}";
      }
   }
}
