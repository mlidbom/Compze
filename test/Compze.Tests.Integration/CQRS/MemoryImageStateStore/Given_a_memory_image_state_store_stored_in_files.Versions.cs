using Compze.DependencyInjection;
using Compze.Must;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Common.Teventive;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public partial class Given_a_memory_image_state_store_stored_in_files
{
   int VocabVersion => Reader.Get<StoredVocab>(VocabId).Version;

   ///<summary>Changes the vocab's meaning in a unit of work, and returns the version of the tevent it publishes.</summary>
   int ChangeVocabMeaning(string meaning)
   {
      var teventVersion = 0;
      RunInUnitOfWork(taggregates =>
      {
         var vocab = taggregates.GetForUpdate<StoredVocab>(VocabId);
         var published = new PublishedTeventRecorder(vocab);
         vocab.ChangeMeaning(meaning);
         teventVersion = published.All.Single().Tevent.TaggregateVersion;
      });
      return teventVersion;
   }

   StorageChanges LoadFilesAgain() => Store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   ///<summary>Writes the vocab's file, before the store first loads, or behind it, as another program does.</summary>
   void WriteVocabFile(string text)
   {
      Directory.CreateDirectory(Path.GetDirectoryName(DefaultVocabPath)!);
      File.WriteAllText(DefaultVocabPath, text);
   }

   public class after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning : Given_a_memory_image_state_store_stored_in_files
   {
      public after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning()
      {
         AddVocab("taberu");
         ChangeVocabMeaning("to eat");
      }

      public class and_another_store_is_started_on_the_folder : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await StartAnotherStoreAsync();
         }

         [PCT] public void the_vocab_is_at_version_2_there() => VocabVersion.Must().Be(2);

         public class and_a_unit_of_work_changes_its_meaning_again : and_another_store_is_started_on_the_folder
         {
            int _teventVersion;

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               _teventVersion = ChangeVocabMeaning("to dine");
            }

            [PCT] public void the_tevent_has_version_3() => _teventVersion.Must().Be(3);
            [PCT] public void the_file_holds_version_3() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabFile(VocabId, "taberu", "to dine", version: 3));
         }
      }

      public class and_the_store_loads_its_files_again : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         public and_the_store_loads_its_files_again() => LoadFilesAgain();

         [PCT] public void the_vocab_is_still_at_version_2() => VocabVersion.Must().Be(2);
      }

      public class and_another_program_sets_the_version_in_its_file_back_to_1_and_the_store_loads_its_files_again : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         readonly StorageChanges _changes;

         public and_another_program_sets_the_version_in_its_file_back_to_1_and_the_store_loads_its_files_again()
         {
            //Written otherwise too: the file's length, and so its stamp, would else be as the store wrote them, if its last write time were.
            WriteVocabFile(SnapshotTexts.SerializeWithAlternateFormatting(new StoredVocabSnapshot(VocabId, "taberu", "to eat"), version: 1));
            _changes = LoadFilesAgain();
         }

         [PCT] public void the_vocab_is_at_the_version_its_file_holds() => VocabVersion.Must().Be(1);
         [PCT] public void the_store_reports_the_vocab_changed() => _changes.Changed.Must().SequenceEqual([VocabId]);
      }
   }

   public class whose_vocab_file_was_written_before_files_held_the_version : Given_a_memory_image_state_store_stored_in_files
   {
      public whose_vocab_file_was_written_before_files_held_the_version() =>
         WriteVocabFile(SnapshotTexts.GetFileTextWithoutVersion(new StoredVocabSnapshot(VocabId, "taberu", "to eat")));

      [PCT] public void the_store_has_the_vocab() => Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      [PCT] public void the_vocab_is_at_version_1() => VocabVersion.Must().Be(1);

      [PCT] public void after_a_unit_of_work_changes_its_meaning_the_file_holds_version_2()
      {
         ChangeVocabMeaning("to dine");
         File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabFile(VocabId, "taberu", "to dine", version: 2));
      }

      [PCT] public void after_the_store_writes_every_taggregate_anew_the_file_holds_version_1()
      {
         Store.RootResolver.Resolve<IMemoryImageStateStore>().WriteAllToStorage();
         File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabFile(VocabId, "taberu", "to eat", version: 1));
      }
   }

   public class whose_vocab_file_holds_an_invalid_version : Given_a_memory_image_state_store_stored_in_files
   {
      string GetLoadFailure(string versionJson)
      {
         WriteVocabFile($$"""{"$version": {{versionJson}}, "Id": "{{VocabId.Value}}", "Question": "taberu", "Meaning": "to eat"}""");
         return Invoking(() => Reader.Get<StoredVocab>(VocabId)).Must().Throw<InvalidOperationException>().Which.Message;
      }

      [PCT] public void a_version_that_is_a_string_fails_the_load_naming_the_file_and_the_member() => GetLoadFailure("\"2\"").Must().Contain(DefaultVocabPath).Contain("$version");
      [PCT] public void a_version_that_is_a_fraction_fails_the_load_naming_the_file_and_the_member() => GetLoadFailure("1.5").Must().Contain(DefaultVocabPath).Contain("$version");
      [PCT] public void version_0_fails_the_load_naming_the_file_and_the_version() => GetLoadFailure("0").Must().Contain(DefaultVocabPath).Contain("version 0");
   }
}
