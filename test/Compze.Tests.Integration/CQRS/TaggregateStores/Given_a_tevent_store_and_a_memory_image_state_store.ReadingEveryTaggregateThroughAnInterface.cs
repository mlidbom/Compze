using Compze.Abstractions;
using Compze.Must;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

///<summary><see cref="ITaggregateStoreBulkReader.GetAllReferences{TTaggregate}"/> through an interface that two classes the memory image state<br/>
/// store keeps implement: <see cref="IStoredNote"/>, which the vocab and the sentence are, and the deck is not.</summary>
public partial class Given_a_tevent_store_and_a_memory_image_state_store
{
   public partial class after_one_unit_of_work_adds_a_user_and_a_vocab
   {
      public class and_a_second_unit_of_work_adds_a_sentence_and_a_deck : after_one_unit_of_work_adds_a_user_and_a_vocab
      {
         readonly EntityId _sentenceId = new(Guid.NewGuid());

         public and_a_second_unit_of_work_adds_a_sentence_and_a_deck() =>
            InUnitOfWork(taggregates =>
            {
               StoredSentence.Create(taggregates, _sentenceId, "watashi wa taberu");
               StoredDeck.Create(taggregates, new EntityId(Guid.NewGuid()));
            });

         IReadOnlyList<EntityId> EveryNote => [..BulkReader.GetAllReferences<IStoredNote>().Select(it => it.Id)];

         [PCT] public void the_bulk_reader_gives_every_note_as_the_vocab_and_the_sentence() =>
            EveryNote.Must().Satisfy(it => it.Count == 2 && it.ToHashSet().SetEquals([_vocabId, _sentenceId]));

         [PCT] public void each_note_the_bulk_reader_gives_reads_as_its_own_class() =>
            BulkReader.GetAllReferences<IStoredNote>().Select(it => it.Current.GetType()).ToHashSet().Must().Satisfy(it => it.SetEquals([typeof(StoredVocab), typeof(StoredSentence)]));

         public class and_a_third_unit_of_work_deletes_the_vocab_adds_a_second_sentence_and_reads_every_note : and_a_second_unit_of_work_adds_a_sentence_and_a_deck
         {
            readonly EntityId _secondSentenceId = new(Guid.NewGuid());
            IReadOnlyList<EntityId> _everyNoteInsideTheUnitOfWork = [];

            public and_a_third_unit_of_work_deletes_the_vocab_adds_a_second_sentence_and_reads_every_note() =>
               InUnitOfWork(taggregates =>
               {
                  taggregates.GetForUpdate<StoredVocab>(_vocabId).Delete();
                  StoredSentence.Create(taggregates, _secondSentenceId, "watashi wa nomu");
                  _everyNoteInsideTheUnitOfWork = EveryNote;
               });

            [PCT] public void inside_the_unit_of_work_every_note_is_the_two_sentences() =>
               _everyNoteInsideTheUnitOfWork.Must().Satisfy(it => it.Count == 2 && it.ToHashSet().SetEquals([_sentenceId, _secondSentenceId]));

            [PCT] public void after_the_commit_every_note_is_the_two_sentences() =>
               EveryNote.Must().Satisfy(it => it.Count == 2 && it.ToHashSet().SetEquals([_sentenceId, _secondSentenceId]));
         }
      }
   }
}
