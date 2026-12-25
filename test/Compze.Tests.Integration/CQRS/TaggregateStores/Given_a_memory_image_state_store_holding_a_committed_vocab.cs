using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

///<summary>A memory image state store persisting vocabs, indexed by their question, in JSON files on a file system in memory, and<br/>
/// holding a vocab that a unit of work of its own committed.</summary>
public class Given_a_memory_image_state_store_holding_a_committed_vocab : UniversalTestBase
{
   readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-state-store-files-in-memory", Guid.NewGuid().ToString("N")));
   readonly IDependencyInjectionContainer _store;
   readonly EntityId _committedVocab = EntityId.New();

   protected Given_a_memory_image_state_store_holding_a_committed_vocab()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.MemoryImageStateStore(store => store.StoreInJsonFiles(_folder, files => files.UseInMemoryFileSystem()
                                                                                              .Taggregate(dependencies => new StoredVocab(dependencies), folder: "vocab")
                                                                                              .Index<StoredVocab, string>(vocab => [vocab.Question])));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _store = builder.Build();
      InUnitOfWork(updater => StoredVocab.Create(updater, _committedVocab, "taberu"));
   }

   protected override async Task DisposeAsyncInternal() => await _store.StopEngineAndDisposeAsync();

   ITaggregateStoreReader Reader => _store.RootResolver.Resolve<ITaggregateStoreReader>();

   ITaggregateIndex<StoredVocab, string> VocabsByQuestion => _store.RootResolver.Resolve<ITaggregateIndex<StoredVocab, string>>();

   void InUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   ///<summary>The <typeparamref name="TException"/> that <paramref name="action"/> throws: null when it throws nothing.</summary>
   static TException? CatchException<TException>(Action action) where TException : Exception
   {
      try
      {
         action();
         return null;
      }
      catch(TException thrown)
      {
         return thrown;
      }
   }

   ///<summary>A unit of work creates a vocab. Then its transaction is rolled back as the transaction's timeout rolls it back, with a<br/>
   /// <see cref="TimeoutException"/> as the cause, before the unit of work ends. Then the unit of work reads and changes vocabs.</summary>
   public class when_the_transaction_of_a_unit_of_work_that_created_a_vocab_is_rolled_back_by_its_timeout_before_the_unit_of_work_ends
      : Given_a_memory_image_state_store_holding_a_committed_vocab
   {
      readonly EntityId _createdVocab = EntityId.New();
      Exception? _additionalVocabCreationError;
      Exception? _committedVocabUpdateError;
      Exception? _createdVocabReadError;
      Exception? _committedVocabReadError;
      Exception? _committedVocabQuestionLookupError;
      readonly Exception? _unitOfWorkError;

      public when_the_transaction_of_a_unit_of_work_that_created_a_vocab_is_rolled_back_by_its_timeout_before_the_unit_of_work_ends() =>
         _unitOfWorkError = CatchException<TransactionException>(() => InUnitOfWork(updater =>
         {
            StoredVocab.Create(updater, _createdVocab, "nomu");
            Transaction.Current!.Rollback(new TimeoutException("The transaction's timeout passed before it completed."));
            _additionalVocabCreationError = CatchException<TransactionException>(() => StoredVocab.Create(updater, EntityId.New(), "miru"));
            _committedVocabUpdateError = CatchException<TransactionException>(() => updater.GetForUpdate<StoredVocab>(_committedVocab));
            _createdVocabReadError = CatchException<TransactionException>(() => Reader.TryGet<StoredVocab>(_createdVocab, out _));
            _committedVocabReadError = CatchException<TransactionException>(() => Reader.Get<StoredVocab>(_committedVocab));
            _committedVocabQuestionLookupError = CatchException<TransactionException>(() => VocabsByQuestion.Lookup("taberu"));
         }));

      [PCT] public void creating_another_vocab_in_it_throws_a_TransactionAbortedException() => _additionalVocabCreationError.Must().Satisfy(it => it is TransactionAbortedException);
      [PCT] public void getting_the_committed_vocab_for_update_in_it_throws_a_TransactionAbortedException() => _committedVocabUpdateError.Must().Satisfy(it => it is TransactionAbortedException);
      [PCT] public void reading_the_vocab_it_created_in_it_throws_a_TransactionAbortedException() => _createdVocabReadError.Must().Satisfy(it => it is TransactionAbortedException);
      [PCT] public void reading_the_committed_vocab_in_it_throws_a_TransactionAbortedException() => _committedVocabReadError.Must().Satisfy(it => it is TransactionAbortedException);
      [PCT] public void looking_up_the_committed_vocab_by_its_question_in_it_throws_a_TransactionAbortedException() => _committedVocabQuestionLookupError.Must().Satisfy(it => it is TransactionAbortedException);

      [PCT] public void the_TransactionAbortedException_says_that_the_transaction_of_the_unit_of_work_has_aborted_before_the_unit_of_work_ended() =>
         _additionalVocabCreationError.Must().Satisfy(it => it!.Message.Contains("The transaction of this unit of work has aborted before the unit of work ended", StringComparison.Ordinal));

      [PCT] public void the_unit_of_work_throws_a_TransactionAbortedException_caused_by_the_TimeoutException() =>
         _unitOfWorkError.Must().Satisfy(it => it is TransactionAbortedException { InnerException: TimeoutException });

      [PCT] public void the_vocab_it_created_is_not_found_after_it() => Reader.TryGet<StoredVocab>(_createdVocab, out _).Must().BeFalse();
   }

   public class when_creating_a_vocab_in_an_isolated_scope_in_the_callers_own_transaction
      : Given_a_memory_image_state_store_holding_a_committed_vocab
   {
      readonly Exception? _vocabCreationError;

      public when_creating_a_vocab_in_an_isolated_scope_in_the_callers_own_transaction()
      {
         using var callersOwn = new TransactionScope(TransactionScopeOption.Required, new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted });
         _vocabCreationError = _store.ScopeFactory.ExecuteInIsolatedScope(scope =>
         {
            var updater = scope.Resolve<ITaggregateStoreUpdater>();
            return CatchException<InvalidOperationException>(() => StoredVocab.Create(updater, EntityId.New(), "nomu"));
         });
      }

      [PCT] public void it_throws_an_InvalidOperationException_saying_that_no_ExecuteUnitOfWork_began_the_transaction() =>
         _vocabCreationError.Must().Satisfy(it => it is InvalidOperationException && it.Message.Contains("an ambient transaction that no ExecuteUnitOfWork began", StringComparison.Ordinal));
   }
}
