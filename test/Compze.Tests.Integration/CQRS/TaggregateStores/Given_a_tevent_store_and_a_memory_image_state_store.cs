using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Typermedia;
using Compze.Tests.Common;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

///<summary>A tevent store persisting users and <see cref="TestTaggregate"/>s, and a memory image state store persisting vocab, sentences and decks,<br/>
/// in one container: one updater, one reader and one bulk reader serve both. Each store persists a second class, for looking up a taggregate<br/>
/// as another class its store persists. The container's engine handles the tevent store's typermedia tueries for both of its classes.<br/>
/// Getting for update asynchronously is in the GettingForUpdateAsynchronously partial, looking up as another class in the<br/>
/// LookingUpAsAnotherClass partial, and cancelling a wait to get for update in the CancellingAWaitToGetForUpdate partial.</summary>
public partial class Given_a_tevent_store_and_a_memory_image_state_store : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly EntityId _userId = EntityId.New();
   readonly EntityId _vocabId = new(Guid.NewGuid());

   protected Given_a_tevent_store_and_a_memory_image_state_store() =>
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             configureContainer: register => register.MemoryImageStateStore(store => store.HoldInMemoryOnly(memory => memory.Taggregate(dependencies => new StoredVocab(dependencies)).Taggregate(dependencies => new StoredSentence(dependencies)).Taggregate(StoredDeck.Empty))),
                                                             composeEngine: engine => engine.RegisterTypermediaHandlers(handle =>
                                                             {
                                                                TeventStoreApi.RegisterHandlersForTaggregate<User, IUserTevent>(handle);
                                                                TeventStoreApi.RegisterHandlersForTaggregate<TestTaggregate, ITestTaggregateTevent>(handle);
                                                             }),
                                                             declareTeventStoreTaggregates: store => store.Taggregate(dependencies => new User(dependencies)).Taggregate(dependencies => new TestTaggregate(dependencies)),
                                                             databaseName: DatabaseName);

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   ITaggregateStoreReader Reader => _container.RootResolver.Resolve<ITaggregateStoreReader>();

   ITaggregateStoreBulkReader BulkReader => _container.RootResolver.Resolve<ITaggregateStoreBulkReader>();

   ITeventStoreReader TeventStoreReader => _container.RootResolver.Resolve<ITeventStoreReader>();

   void InUnitOfWork(Action<ITaggregateStoreUpdater> work) => _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.TaggregateStoreUpdater()));

   void AddUserAndVocab(ITaggregateStoreUpdater taggregates)
   {
      User.Register(taggregates, "registered@example.com", "password", _userId);
      StoredVocab.Create(taggregates, _vocabId, "taberu");
   }

   static string GetInvalidOperationMessage(Action action) => Invoking(action).Must().Throw<InvalidOperationException>().Which.Message;

   ///<summary>Whether <paramref name="message"/> names the taggregate <paramref name="id"/>, the <paramref name="heldClass"/> its store holds<br/>
   /// it as, and the <paramref name="requestedClass"/> used in the lookup.</summary>
   static bool ContainsIdAndBothClasses(string message, EntityId id, Type heldClass, Type requestedClass) =>
      message.Contains(id.ToString(), StringComparison.Ordinal)
   && message.Contains(heldClass.FullName!, StringComparison.Ordinal)
   && message.Contains(requestedClass.FullName!, StringComparison.Ordinal);

   public partial class after_one_unit_of_work_adds_a_user_and_a_vocab : Given_a_tevent_store_and_a_memory_image_state_store
   {
      public after_one_unit_of_work_adds_a_user_and_a_vocab() => InUnitOfWork(AddUserAndVocab);

      [PCT] public void the_reader_gets_the_user() => Reader.Get<User>(_userId).Email.Must().Be("registered@example.com");
      [PCT] public void the_reader_gets_the_vocab() => Reader.Get<StoredVocab>(_vocabId).Question.Must().Be("taberu");
      [PCT] public void publishing_on_the_user_the_reader_gets_throws() => Invoking(() => Reader.Get<User>(_userId).ChangeEmail("changed@example.com")).Must().Throw<InvalidOperationException>();
      [PCT] public void the_bulk_reader_gives_every_user_as_the_added_user() => BulkReader.GetAllReferences<User>().Select(it => it.Id).Must().SequenceEqual([_userId]);
      [PCT] public void the_bulk_reader_gives_every_vocab_as_the_added_vocab() => BulkReader.GetAllReferences<StoredVocab>().Select(it => it.Id).Must().SequenceEqual([_vocabId]);
      [PCT] public void the_reference_the_bulk_reader_gives_for_the_user_gives_its_email() => BulkReader.GetAllReferences<User>().Single().Current.Email.Must().Be("registered@example.com");

      public class and_a_second_unit_of_work_registers_another_user_deletes_the_first_and_retrieves_every_user : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly EntityId _otherUserId = EntityId.New();
         IReadOnlyList<EntityId> _userIdsInUnitOfWork = [];

         public and_a_second_unit_of_work_registers_another_user_deletes_the_first_and_retrieves_every_user() =>
            InUnitOfWork(taggregates =>
            {
               User.Register(taggregates, "other@example.com", "password", _otherUserId);
               taggregates.GetForUpdate<User>(_userId).Delete();
               _userIdsInUnitOfWork = [..BulkReader.GetAllReferences<User>().Select(it => it.Id)];
            });

         [PCT] public void inside_the_unit_of_work_every_user_is_the_other_user() => _userIdsInUnitOfWork.Must().SequenceEqual([_otherUserId]);
         [PCT] public void after_the_commit_every_user_is_the_other_user() => BulkReader.GetAllReferences<User>().Select(it => it.Id).Must().SequenceEqual([_otherUserId]);
      }

      public class and_a_second_unit_of_work_deletes_both : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         bool _userFoundInUnitOfWork = true, _vocabFoundInUnitOfWork = true;
         bool _userFoundForUpdateInUnitOfWork = true, _vocabFoundForUpdateInUnitOfWork = true;
         IReadOnlyList<EntityId> _userIdsInUnitOfWork = [], _vocabIdsInUnitOfWork = [];

         public and_a_second_unit_of_work_deletes_both() =>
            InUnitOfWork(taggregates =>
            {
               taggregates.GetForUpdate<User>(_userId).Delete();
               taggregates.GetForUpdate<StoredVocab>(_vocabId).Delete();
               _userFoundInUnitOfWork = Reader.TryGet(_userId, out User? _);
               _vocabFoundInUnitOfWork = Reader.TryGet(_vocabId, out StoredVocab? _);
               _userFoundForUpdateInUnitOfWork = taggregates.TryGetForUpdate(_userId, out User? _);
               _vocabFoundForUpdateInUnitOfWork = taggregates.TryGetForUpdate(_vocabId, out StoredVocab? _);
               _userIdsInUnitOfWork = [..BulkReader.GetAllReferences<User>().Select(it => it.Id)];
               _vocabIdsInUnitOfWork = [..BulkReader.GetAllReferences<StoredVocab>().Select(it => it.Id)];
            });

         [PCT] public void inside_the_unit_of_work_the_reader_found_no_user() => _userFoundInUnitOfWork.Must().BeFalse();
         [PCT] public void inside_the_unit_of_work_the_reader_found_no_vocab() => _vocabFoundInUnitOfWork.Must().BeFalse();
         [PCT] public void inside_the_unit_of_work_getting_the_user_for_update_found_nothing() => _userFoundForUpdateInUnitOfWork.Must().BeFalse();
         [PCT] public void inside_the_unit_of_work_getting_the_vocab_for_update_found_nothing() => _vocabFoundForUpdateInUnitOfWork.Must().BeFalse();
         [PCT] public void inside_the_unit_of_work_every_user_was_none() => _userIdsInUnitOfWork.Must().BeEmpty();
         [PCT] public void inside_the_unit_of_work_every_vocab_was_none() => _vocabIdsInUnitOfWork.Must().BeEmpty();
         [PCT] public void the_reader_gets_no_user() => Reader.TryGet(_userId, out User? _).Must().BeFalse();
         [PCT] public void the_reader_gets_no_vocab() => Reader.TryGet(_vocabId, out StoredVocab? _).Must().BeFalse();
         [PCT] public void getting_the_user_throws() => Invoking(() => Reader.Get<User>(_userId)).Must().Throw<Exception>();
         [PCT] public void the_bulk_reader_gives_no_user() => BulkReader.GetAllReferences<User>().Must().BeEmpty();
         [PCT] public void the_bulk_reader_gives_no_vocab() => BulkReader.GetAllReferences<StoredVocab>().Must().BeEmpty();
         [PCT] public void the_tevent_store_persists_the_users_history_ending_with_the_deleted_tevent() => TeventStoreReader.GetHistory(_userId).Select(it => it.Tevent.GetType().Name).Must().SequenceEqual([nameof(UserRegistered), nameof(UserDeleted)]);
         [PCT] public void the_tevent_store_gives_the_users_version_before_the_deletion() => TeventStoreReader.GetReadOnlyCopyOfVersion<User>(_userId, 1).Email.Must().Be("registered@example.com");
      }

      public class and_a_second_unit_of_work_deletes_both_and_then_fails : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         public and_a_second_unit_of_work_deletes_both_and_then_fails() =>
            Invoking(() => InUnitOfWork(taggregates =>
            {
               taggregates.GetForUpdate<User>(_userId).Delete();
               taggregates.GetForUpdate<StoredVocab>(_vocabId).Delete();
               throw new InvalidOperationException("The unit of work fails.");
            })).Must().Throw<InvalidOperationException>();

         [PCT] public void the_reader_still_gets_the_user() => Reader.Get<User>(_userId).Email.Must().Be("registered@example.com");
         [PCT] public void the_reader_still_gets_the_vocab() => Reader.Get<StoredVocab>(_vocabId).Question.Must().Be("taberu");
         [PCT] public void the_tevent_store_persists_the_users_history_without_the_deleted_tevent() => TeventStoreReader.GetHistory(_userId).Select(it => it.Tevent.GetType().Name).Must().SequenceEqual([nameof(UserRegistered)]);
      }

      public class and_a_second_unit_of_work_deletes_the_user_and_then_changes_its_email : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly Exception _exception;

         public and_a_second_unit_of_work_deletes_the_user_and_then_changes_its_email() =>
            _exception = Invoking(() => InUnitOfWork(taggregates =>
            {
               var user = taggregates.GetForUpdate<User>(_userId);
               user.Delete();
               user.ChangeEmail("changed@example.com");
            })).Must().Throw<Exception>().Which;

         [PCT] public void the_exception_names_the_user_and_the_tevent() => _exception.Message.Must().Satisfy(it => it.Contains(_userId.ToString(), StringComparison.Ordinal) && it.Contains(nameof(UserChangedEmail), StringComparison.Ordinal));
         [PCT] public void the_reader_gets_the_user_as_it_was() => Reader.Get<User>(_userId).Email.Must().Be("registered@example.com");
      }

      public class and_a_second_unit_of_work_deletes_the_vocab_and_then_changes_its_meaning : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly Exception _exception;

         public and_a_second_unit_of_work_deletes_the_vocab_and_then_changes_its_meaning() =>
            _exception = Invoking(() => InUnitOfWork(taggregates =>
            {
               var vocab = taggregates.GetForUpdate<StoredVocab>(_vocabId);
               vocab.Delete();
               vocab.ChangeMeaning("to eat");
            })).Must().Throw<Exception>().Which;

         [PCT] public void the_exception_names_the_vocab_and_the_tevent() => _exception.Message.Must().Satisfy(it => it.Contains(_vocabId.ToString(), StringComparison.Ordinal) && it.Contains(nameof(StoredVocabMeaningChanged), StringComparison.Ordinal));
         [PCT] public void the_reader_gets_the_vocab_as_it_was() => Reader.Get<StoredVocab>(_vocabId).Question.Must().Be("taberu");
      }

      public class and_a_second_unit_of_work_changes_both : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly User _userBefore;
         readonly StoredVocab _vocabBefore;

         public and_a_second_unit_of_work_changes_both()
         {
            _userBefore = Reader.Get<User>(_userId);
            _vocabBefore = Reader.Get<StoredVocab>(_vocabId);
            InUnitOfWork(taggregates =>
            {
               taggregates.GetForUpdate<User>(_userId).ChangeEmail("changed@example.com");
               taggregates.GetForUpdate<StoredVocab>(_vocabId).ChangeMeaning("to eat");
            });
         }

         [PCT] public void the_reader_gets_the_users_new_email() => Reader.Get<User>(_userId).Email.Must().Be("changed@example.com");
         [PCT] public void the_reader_gets_the_vocabs_new_meaning() => Reader.Get<StoredVocab>(_vocabId).Meaning.Must().Be("to eat");
         [PCT] public void the_user_is_equal_to_the_user_before_the_change() => (Reader.Get<User>(_userId) == _userBefore).Must().BeTrue();
         [PCT] public void the_vocab_is_equal_to_the_vocab_before_the_change() => (Reader.Get<StoredVocab>(_vocabId) == _vocabBefore).Must().BeTrue();
      }

      public class and_a_second_unit_of_work_changes_both_and_then_fails : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         public and_a_second_unit_of_work_changes_both_and_then_fails() =>
            Invoking(() => InUnitOfWork(taggregates =>
            {
               taggregates.GetForUpdate<User>(_userId).ChangeEmail("changed@example.com");
               taggregates.GetForUpdate<StoredVocab>(_vocabId).ChangeMeaning("to eat");
               throw new InvalidOperationException("The unit of work fails.");
            })).Must().Throw<InvalidOperationException>();

         [PCT] public void the_reader_gets_the_users_email_from_before() => Reader.Get<User>(_userId).Email.Must().Be("registered@example.com");
         [PCT] public void the_reader_gets_the_vocabs_meaning_from_before() => Reader.Get<StoredVocab>(_vocabId).Meaning.Must().Be("");
      }

      public class and_a_second_unit_of_work_gets_the_user_for_update_and_then_reads_it : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         User? _gotForUpdate;
         User? _read;

         public and_a_second_unit_of_work_gets_the_user_for_update_and_then_reads_it() =>
            InUnitOfWork(taggregates =>
            {
               _gotForUpdate = taggregates.GetForUpdate<User>(_userId);
               _gotForUpdate.ChangeEmail("changed@example.com");
               _read = Reader.Get<User>(_userId);
            });

         [PCT] public void the_reader_got_the_instance_the_unit_of_work_got_for_update() => _read.Must().ReferenceEqual(_gotForUpdate);
      }

      public class and_a_second_unit_of_work_gets_the_user_for_update_and_then_gets_it_for_update_in_a_scope_of_its_own : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         User? _gotForUpdate;
         User? _instanceInOtherScope;

         public and_a_second_unit_of_work_gets_the_user_for_update_and_then_gets_it_for_update_in_a_scope_of_its_own() =>
            InUnitOfWork(taggregates =>
            {
               _gotForUpdate = taggregates.GetForUpdate<User>(_userId);
               _instanceInOtherScope = _container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.TaggregateStoreUpdater().GetForUpdate<User>(_userId));
            });

         [PCT] public void the_other_scope_got_the_instance_the_unit_of_work_got_for_update() => _instanceInOtherScope.Must().ReferenceEqual(_gotForUpdate);
      }
   }

   public class after_three_units_of_work_each_register_a_user : Given_a_tevent_store_and_a_memory_image_state_store
   {
      readonly EntityId[] _userIds = [EntityId.New(), EntityId.New(), EntityId.New()];

      public after_three_units_of_work_each_register_a_user()
      {
         foreach(var id in _userIds)
            InUnitOfWork(taggregates => User.Register(taggregates, $"{id}@example.com", "password", id));
      }

      [PCT] public void the_bulk_reader_gives_the_three_users() => BulkReader.GetAllReferences<User>().Select(it => it.Id).ToList().Must().Satisfy(it => it.Count == 3 && _userIds.All(it.Contains));
   }

   public class after_one_unit_of_work_creates_a_user_and_a_vocab : Given_a_tevent_store_and_a_memory_image_state_store
   {
      public after_one_unit_of_work_creates_a_user_and_a_vocab() =>
         InUnitOfWork(taggregates =>
         {
            User.Register(taggregates, "registered@example.com", "password", _userId);
            StoredVocab.Create(taggregates, _vocabId, "taberu");
         });

      [PCT] public void creating_a_user_with_the_users_id_throws() =>
         Invoking(() => InUnitOfWork(taggregates => User.Register(taggregates, "another@example.com", "password", _userId))).Must().Throw<Exception>();

      [PCT] public void creating_a_vocab_with_the_vocabs_id_throws_naming_the_vocab() =>
         GetInvalidOperationMessage(() => InUnitOfWork(taggregates => StoredVocab.Create(taggregates, _vocabId, "nomu"))).Must().Contain(_vocabId.ToString());
   }

   ///<summary>The taggregate has no id then, since only its created tevent gives it one.</summary>
   public class completing_a_unit_of_work_that_caught_the_exception_of_publishing_another_tevent_than_the_created_on_a_new_taggregate : Given_a_tevent_store_and_a_memory_image_state_store
   {
      [PCT] public void throws_saying_a_publish_failed_on_the_new_user() =>
         GetAbortedMessage(taggregates => taggregates.Create<User>().ChangeEmail("changed@example.com")).Must().Contain($"A publish failed on a new {nameof(User)}");

      [PCT] public void throws_saying_a_publish_failed_on_the_new_vocab() =>
         GetAbortedMessage(taggregates => taggregates.Create<StoredVocab>().ChangeMeaning("to eat")).Must().Contain($"A publish failed on a new {nameof(StoredVocab)}");

      string GetAbortedMessage(Action<ITaggregateStoreUpdater> failingPublish) =>
         Invoking(() => InUnitOfWork(taggregates => Invoking(() => failingPublish(taggregates)).Must().Throw<Exception>()))
           .Must().Throw<TransactionAbortedException>().Which.Message;
   }

   public class after_a_unit_of_work_that_adds_a_user_and_a_vocab_fails : Given_a_tevent_store_and_a_memory_image_state_store
   {
      public after_a_unit_of_work_that_adds_a_user_and_a_vocab_fails() =>
         Invoking(() => InUnitOfWork(taggregates =>
         {
            AddUserAndVocab(taggregates);
            throw new InvalidOperationException("The unit of work fails.");
         })).Must().Throw<InvalidOperationException>();

      [PCT] public void the_reader_gets_no_user() => Reader.TryGet(_userId, out User? _).Must().BeFalse();
      [PCT] public void the_reader_gets_no_vocab() => Reader.TryGet(_vocabId, out StoredVocab? _).Must().BeFalse();
   }
}
