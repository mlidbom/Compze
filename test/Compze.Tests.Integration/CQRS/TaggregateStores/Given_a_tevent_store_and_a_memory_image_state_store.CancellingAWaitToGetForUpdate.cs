using System.Transactions;
using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

///<summary>Cancelling, with the <see cref="CancellationToken"/> that each of <see cref="ITaggregateStoreUpdater"/>'s gets for update takes, a<br/>
/// unit of work's wait to get a taggregate for update that another unit of work holds, in both stores. The specification cancels once<br/>
/// the units of work wait: in the tevent store, once the database server shows them waiting for the taggregates' locks.</summary>
public partial class Given_a_tevent_store_and_a_memory_image_state_store
{
   ///<summary>The domain database of the container, on the test database pool, which the tevent store persists its tevents in.</summary>
   const string DatabaseName = "taggregate-stores";

   ///<summary>How long the specification waits for the units of work to wait, and for each to end.</summary>
   static readonly TimeSpan CompletionTimeout = TimeSpan.FromSeconds(30);

   const string Cancelled = "cancelled, with an OperationCanceledException carrying the cancelled token";

   IReservedDatabase ReservedDatabase => _container.RootResolver.Resolve<IDbPool>().DatabaseFor(DatabaseName);

   ///<summary>How <paramref name="unitOfWork"/> ended, in words, once it has, or that it hadn't within <see cref="CompletionTimeout"/>: <see cref="Cancelled"/><br/>
   /// when its wait ended with an <see cref="OperationCanceledException"/> carrying <paramref name="cancelledToken"/>. Any other exception<br/>
   /// it ended with, this throws.</summary>
   static async Task<string> GetCompletionOutcomeAsync(Task unitOfWork, CancellationToken cancelledToken)
   {
      try
      {
         //Not the cancelled token: what is awaited is how the unit of work ends, cancelled or not.
         await unitOfWork.WaitAsync(CompletionTimeout, CancellationToken.None);
         return "completed";
      }
      catch(OperationCanceledException cancelled)
      {
         return cancelled.CancellationToken == cancelledToken ? Cancelled : $"cancelled, with an OperationCanceledException carrying another token: {cancelled}";
      }
      catch(TimeoutException)
      {
         return $"still waiting after {CompletionTimeout}";
      }
   }

   public partial class after_one_unit_of_work_adds_a_user_and_a_vocab
   {
      ///<summary>The second unit of work runs on a thread of its own, and completes once the specification lets it, or at its end.</summary>
      public class and_a_second_unit_of_work_holds_for_update_the_user_the_vocab_and_an_id_of_each_store_that_neither_holds : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly EntityId _idOfNoUser = EntityId.New();
         readonly EntityId _idOfNoVocab = new(Guid.NewGuid());
         readonly IThreadGate _secondUnitOfWorkCompletionGate = IThreadGate.NewClosed(WaitTimeout.Seconds(60), "the second unit of work completes");
         Task _secondUnitOfWork = Task.CompletedTask;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _secondUnitOfWork = Task.RunOnDedicatedThreadAsync(() => InUnitOfWork(taggregates =>
            {
               taggregates.GetForUpdate<User>(_userId);
               taggregates.GetForUpdate<StoredVocab>(_vocabId);
               taggregates.TryGetForUpdate(_idOfNoUser, out User? _);
               taggregates.TryGetForUpdate(_idOfNoVocab, out StoredVocab? _);
               _secondUnitOfWorkCompletionGate.AwaitPassThrough();
            }));
            await _secondUnitOfWorkCompletionGate.AwaitQueueLengthEqualToAsync(1);
         }

         async Task ReleaseSecondUnitOfWorkAsync()
         {
            _secondUnitOfWorkCompletionGate.Open();
            await _secondUnitOfWork;
         }

         protected override async Task DisposeAsyncInternal()
         {
            await ReleaseSecondUnitOfWorkAsync();
            await base.DisposeAsyncInternal();
         }

         ///<summary>A unit of work, on a thread of its own, that waits to <paramref name="getForUpdate"/> a taggregate.</summary>
         Task StartSynchronousUpdateWait(Action<ITaggregateStoreUpdater> getForUpdate) =>
            Task.RunOnDedicatedThreadAsync(() => InUnitOfWork(getForUpdate));

         ///<summary>Starts a unit of work on the thread pool. <paramref name="getForUpdate"/> waits for the lock on the<br/>
         /// taggregate without blocking a thread.</summary>
         Task StartAsynchronousUpdateWait(Func<ITaggregateStoreUpdater, Task> getForUpdate) =>
            Task.Run(() => InUnitOfWorkAsync(getForUpdate));

         ///<summary>A unit of work waits for each taggregate that the second holds, through each way to get it for update: the four for the<br/>
         /// user and the vocab, and the two that try for the ids that neither store holds. Then the specification cancels them all.</summary>
         public class and_a_unit_of_work_waiting_for_each_of_them_through_each_get_for_update_is_cancelled : and_a_second_unit_of_work_holds_for_update_the_user_the_vocab_and_an_id_of_each_store_that_neither_holds
         {
            const int TeventStoreWaiterCount = 6;
            IReadOnlyList<string> _completedWaitsBeforeCancellation = [];
            IReadOnlyDictionary<string, string> _waitOutcomes = new Dictionary<string, string>();

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               using var cancellation = new CancellationTokenSource();
               var token = cancellation.Token;
               var waits = new Dictionary<string, Task>
               {
                  ["GetForUpdate of the user"] = StartSynchronousUpdateWait(taggregates => taggregates.GetForUpdate<User>(_userId, token)),
                  ["TryGetForUpdate of the user"] = StartSynchronousUpdateWait(taggregates => taggregates.TryGetForUpdate(_userId, out User? _, token)),
                  ["GetForUpdateAsync of the user"] = StartAsynchronousUpdateWait(taggregates => taggregates.GetForUpdateAsync<User>(_userId, token)),
                  ["TryGetForUpdateAsync of the user"] = StartAsynchronousUpdateWait(taggregates => taggregates.TryGetForUpdateAsync<User>(_userId, token)),
                  ["TryGetForUpdate of the id of no user"] = StartSynchronousUpdateWait(taggregates => taggregates.TryGetForUpdate(_idOfNoUser, out User? _, token)),
                  ["TryGetForUpdateAsync of the id of no user"] = StartAsynchronousUpdateWait(taggregates => taggregates.TryGetForUpdateAsync<User>(_idOfNoUser, token)),
                  ["GetForUpdate of the vocab"] = StartSynchronousUpdateWait(taggregates => taggregates.GetForUpdate<StoredVocab>(_vocabId, token)),
                  ["TryGetForUpdate of the vocab"] = StartSynchronousUpdateWait(taggregates => taggregates.TryGetForUpdate(_vocabId, out StoredVocab? _, token)),
                  ["GetForUpdateAsync of the vocab"] = StartAsynchronousUpdateWait(taggregates => taggregates.GetForUpdateAsync<StoredVocab>(_vocabId, token)),
                  ["TryGetForUpdateAsync of the vocab"] = StartAsynchronousUpdateWait(taggregates => taggregates.TryGetForUpdateAsync<StoredVocab>(_vocabId, token)),
                  ["TryGetForUpdate of the id of no vocab"] = StartSynchronousUpdateWait(taggregates => taggregates.TryGetForUpdate(_idOfNoVocab, out StoredVocab? _, token)),
                  ["TryGetForUpdateAsync of the id of no vocab"] = StartAsynchronousUpdateWait(taggregates => taggregates.TryGetForUpdateAsync<StoredVocab>(_idOfNoVocab, token))
               };
               await ReservedDatabase.AwaitSessionsWaitingForALockAsync(TeventStoreWaiterCount, CompletionTimeout);
               _completedWaitsBeforeCancellation = [..waits.Where(it => it.Value.IsCompleted).Select(it => it.Key)];
               await cancellation.CancelAsync();
               _waitOutcomes = (await Task.WhenAll(waits.Select(async it => (Wait: it.Key, HowItEnded: await GetCompletionOutcomeAsync(it.Value, token)))))
                 .ToDictionary(it => it.Wait, it => it.HowItEnded);
            }

            [PCT] public void no_wait_ended_before_the_cancellation() => _completedWaitsBeforeCancellation.Must().BeEmpty();

            [PCT] public void each_wait_ended_with_an_OperationCanceledException_carrying_the_cancelled_token() =>
               _waitOutcomes.Must().Satisfy(it => it.Count == 12 && it.Values.All(outcome => outcome == Cancelled));

            public class and_once_the_second_unit_of_work_completes_a_fourth_gets_each_of_them_for_update_changes_the_user_and_the_vocab_and_adds_a_user_and_a_vocab_with_the_ids_neither_store_held
               : and_a_unit_of_work_waiting_for_each_of_them_through_each_get_for_update_is_cancelled
            {
               protected override async Task InitializeAsyncInternal()
               {
                  await base.InitializeAsyncInternal();
                  await ReleaseSecondUnitOfWorkAsync();
                  InUnitOfWork(taggregates =>
                  {
                     taggregates.GetForUpdate<User>(_userId).ChangeEmail("changed@example.com");
                     taggregates.GetForUpdate<StoredVocab>(_vocabId).ChangeMeaning("to eat");
                     if(!taggregates.TryGetForUpdate(_idOfNoUser, out User? _)) User.Register(taggregates, "added@example.com", "password", _idOfNoUser);
                     if(!taggregates.TryGetForUpdate(_idOfNoVocab, out StoredVocab? _)) StoredVocab.Create(taggregates, _idOfNoVocab, "nomu");
                  });
               }

               [PCT] public void the_reader_gets_the_users_changed_email() => Reader.Get<User>(_userId).Email.Must().Be("changed@example.com");
               [PCT] public void the_reader_gets_the_vocabs_changed_meaning() => Reader.Get<StoredVocab>(_vocabId).Meaning.Must().Be("to eat");
               [PCT] public void the_reader_gets_the_added_user() => Reader.Get<User>(_idOfNoUser).Email.Must().Be("added@example.com");
               [PCT] public void the_reader_gets_the_added_vocab() => Reader.Get<StoredVocab>(_idOfNoVocab).Question.Must().Be("nomu");
            }
         }

         ///<summary>A unit of work that catches the cancellation, as code that goes on after it might, and completes.</summary>
         public class and_a_unit_of_work_that_adds_a_deck_catches_the_cancellation_of_its_wait_to_get_the_user_for_update_and_completes : and_a_second_unit_of_work_holds_for_update_the_user_the_vocab_and_an_id_of_each_store_that_neither_holds
         {
            readonly EntityId _deckId = new(Guid.NewGuid());
            Task _unitOfWork = Task.CompletedTask;

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               using var cancellation = new CancellationTokenSource();
               _unitOfWork = Task.RunOnDedicatedThreadAsync(() => InUnitOfWork(taggregates =>
               {
                  StoredDeck.Create(taggregates, _deckId);
                  try
                  {
                     taggregates.GetForUpdate<User>(_userId, cancellation.Token);
                  }
                  catch(OperationCanceledException) {} //What this specifies: a unit of work that goes on after its get for update was cancelled.
               }));
               await ReservedDatabase.AwaitSessionsWaitingForALockAsync(1, CompletionTimeout);
               await cancellation.CancelAsync();
               //The specifications read how it ended.
               await _unitOfWork.WaitAsync(CompletionTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            [PCT] public async Task completing_the_unit_of_work_throws_a_TransactionAbortedException() =>
               await InvokingAsync(() => _unitOfWork.WaitAsync(TimeSpan.Zero)).Must().ThrowAsync<TransactionAbortedException>();

            [PCT] public void the_reader_finds_no_deck() => Reader.TryGet(_deckId, out StoredDeck? _).Must().BeFalse();
         }
      }
   }
}
