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
      readonly ITaggregateReference<ITaggregate> _user;
      readonly ITaggregateReference<StoredVocab> _vocab;

      public after_reading_references_to_all_users_and_vocab()
      {
         _user = BulkReader.ReferencesToAll<User>().Single();
         _vocab = BulkReader.ReferencesToAll<StoredVocab>().Single();
      }

      [PCT] public void CurrentIfPresent_reads_the_instances_held_for_update() =>
         InUnitOfWork(taggregates =>
         {
            var user = taggregates.GetForUpdate<User>(_userId);
            var vocab = taggregates.GetForUpdate<StoredVocab>(_vocabId);
            _user.CurrentIfPresent.Must().Satisfy(it => it is Option<ITaggregate>.Some some && ReferenceEquals(some.Value, user));
            _vocab.CurrentIfPresent.Must().Satisfy(it => it is Option<StoredVocab>.Some some && ReferenceEquals(some.Value, vocab));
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
            _user.CurrentIfPresent.Must().Satisfy(it => it is Option<ITaggregate>.None);
            _vocab.CurrentIfPresent.Must().Satisfy(it => it is Option<StoredVocab>.None);
         }
      }
   }
}
