using System.Transactions;
using Compze.Abstractions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Must;
using Compze.Teventive;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

public partial class Given_a_tevent_store_and_a_memory_image_state_store
{
   public partial class after_one_unit_of_work_adds_a_user_and_a_vocab
   {
      [PCT] public Task while_one_get_for_update_is_waiting_a_second_is_refused_and_can_be_retried_after_the_first_returns()
      {
         var other = EntityId.New();
         return WhileAnotherUnitOfWorkHoldsAVocabLock(async (lockedId, release) =>
            await InUnitOfWorkAsync(async taggregates =>
            {
               var first = taggregates.TryGetForUpdateAsync<StoredVocab>(lockedId);
               try
               {
                  first.IsCompleted.Must().BeFalse();
                  var refused = await InvokingAsync(() => taggregates.TryGetForUpdateAsync<StoredVocab>(other))
                                     .Must().ThrowAsync<InvalidOperationException>();
                  refused.Which.Message.Must().Contain("one at a time");
               }
               finally
               {
                  release();
                  await first;
               }
               (await taggregates.TryGetForUpdateAsync<StoredVocab>(other)).Must().BeNull();
            }));
      }

      [PCT] public async Task while_the_memory_image_state_store_is_waiting_a_read_or_publish_on_a_held_user_is_refused_before_it_changes()
      {
         await WhileAnotherUnitOfWorkHoldsAVocabLock(async (lockedId, release) =>
            await InUnitOfWorkAsync(async taggregates =>
            {
               var user = await taggregates.GetForUpdateAsync<User>(_userId);
               var first = taggregates.TryGetForUpdateAsync<StoredVocab>(lockedId);
               try
               {
                  Invoking(() => Reader.Get<User>(_userId)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("one at a time");
                  Invoking(() => user.ChangeEmail("refused@example.com")).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("one at a time");
                  Invoking(() => ((ITaggregate)user).Commit(_ => {})).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("one at a time");
                  user.Email.Must().Be("registered@example.com");
               }
               finally
               {
                  release();
                  await first;
               }
               user.ChangeEmail("accepted@example.com");
            }));

         Reader.Get<User>(_userId).Email.Must().Be("accepted@example.com");
         TeventStoreReader.GetHistory(_userId).Count(it => it.Tevent is IUserChangedEmail).Must().Be(1);
      }

      [PCT] public void a_transaction_participant_enlisting_after_a_read_and_before_the_first_update_can_change_the_vocab_at_prepare()
      {
         InUnitOfWork(taggregates =>
         {
            taggregates.Get<StoredVocab>(_vocabId);
            new VolatileLambdaTransactionParticipant(EnlistmentOptions.EnlistDuringPrepareRequired,
               onPrepare: () => taggregates.GetForUpdate<StoredVocab>(_vocabId).ChangeMeaning("changed at prepare"))
              .EnsureEnlistedInAnyAmbientTransaction();
            taggregates.GetForUpdate<StoredVocab>(_vocabId);
         });
         Reader.Get<StoredVocab>(_vocabId).Meaning.Must().Be("changed at prepare");
      }

      [PCT] public Task returning_from_the_unit_of_work_with_a_get_for_update_still_pending_rolls_back_its_changes() =>
         WhileAnotherUnitOfWorkHoldsAVocabLock(async (lockedId, _) =>
         {
            Task<StoredVocab?> pending = null!;
            var rollback = await InvokingAsync(() => InUnitOfWorkAsync(async taggregates =>
            {
               (await taggregates.GetForUpdateAsync<StoredVocab>(_vocabId)).ChangeMeaning("uncommitted");
               pending = taggregates.TryGetForUpdateAsync<StoredVocab>(lockedId);
            })).Must().ThrowAsync<TransactionAbortedException>();
            rollback.Which.GetBaseException().Message.Must().Contain("one at a time");
            await InvokingAsync(() => pending).Must().ThrowAsync<TransactionException>();
            Reader.Get<StoredVocab>(_vocabId).Meaning.Must().Be("");
         });

      ///<summary>Holds the lock of an absent vocab in a separate transaction. The first get for its ID waits until
      /// <paramref name="work"/> releases it or returns.</summary>
      async Task WhileAnotherUnitOfWorkHoldsAVocabLock(Func<EntityId, Action, Task> work)
      {
         var lockedId = EntityId.New();
         var release = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
         var holder = InUnitOfWorkAsync(async taggregates =>
         {
            await taggregates.TryGetForUpdateAsync<StoredVocab>(lockedId);
            await release.AwaitPassThroughAsync();
         });
         try
         {
            await release.AwaitQueueLengthEqualToAsync(1);
            await work(lockedId, () => release.Open());
         }
         finally
         {
            release.Open();
            await holder;
         }
      }
   }
}
