using Compze.Abstractions;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

public partial class Given_a_tevent_store_and_a_memory_image_state_store
{
   public class after_reading_references_to_all_users_and_vocab : after_one_unit_of_work_adds_a_user_and_a_vocab
   {
      readonly IReadOnlyCollection<ITaggregateReference<ITaggregate>> _userReferences;
      readonly IReadOnlyCollection<ITaggregateReference<StoredVocab>> _vocabReferences;

      public after_reading_references_to_all_users_and_vocab()
      {
         _userReferences = BulkReader.GetAllReferences<User>();
         _vocabReferences = BulkReader.GetAllReferences<StoredVocab>();
      }

      [PCT] public void CurrentIfPresent_reads_the_instances_held_for_update() =>
         InUnitOfWork(taggregates =>
         {
            var user = taggregates.GetForUpdate<User>(_userId);
            var vocab = taggregates.GetForUpdate<StoredVocab>(_vocabId);
            _userReferences.Single().CurrentIfPresent.Must().Satisfy(it => it is Option<ITaggregate>.Some some && ReferenceEquals(some.Value, user));
            _vocabReferences.Single().CurrentIfPresent.Must().Satisfy(it => it is Option<StoredVocab>.Some some && ReferenceEquals(some.Value, vocab));
         });

      [PCT] public void CurrentIfPresent_is_None_inside_the_unit_of_work_that_deletes_both_and_after_it_commits()
      {
         InUnitOfWork(taggregates =>
         {
            taggregates.GetForUpdate<User>(_userId).Delete();
            taggregates.GetForUpdate<StoredVocab>(_vocabId).Delete();
            BothReferencesReadNone();
         });
         BothReferencesReadNone();

         void BothReferencesReadNone()
         {
            _userReferences.Single().CurrentIfPresent.Must().Satisfy(it => it is Option<ITaggregate>.None);
            _vocabReferences.Single().CurrentIfPresent.Must().Satisfy(it => it is Option<StoredVocab>.None);
         }
      }

      [PCT] public void StillPresent_skips_a_taggregate_deleted_between_two_calls_to_MoveNext()
      {
         using var taggregates = _userReferences.Concat(_vocabReferences).StillPresent().GetEnumerator();
         taggregates.MoveNext().Must().BeTrue();
         taggregates.Current.Id.Must().Be(_userId);
         InUnitOfWork(updater => updater.GetForUpdate<StoredVocab>(_vocabId).Delete());
         taggregates.MoveNext().Must().BeFalse();
      }

      [PCT] public void each_enumeration_of_StillPresent_skips_users_and_vocab_deleted_since_GetAllReferences()
      {
         var users = _userReferences.StillPresent();
         var vocab = _vocabReferences.StillPresent();
         users.Select(it => it.Id).Must().SequenceEqual([_userId]);
         vocab.Select(it => it.Id).Must().SequenceEqual([_vocabId]);

         InUnitOfWork(taggregates =>
         {
            taggregates.GetForUpdate<User>(_userId).Delete();
            taggregates.GetForUpdate<StoredVocab>(_vocabId).Delete();
            users.Must().BeEmpty();
            vocab.Must().BeEmpty();
         });
         users.Must().BeEmpty();
         vocab.Must().BeEmpty();
      }
   }
}
