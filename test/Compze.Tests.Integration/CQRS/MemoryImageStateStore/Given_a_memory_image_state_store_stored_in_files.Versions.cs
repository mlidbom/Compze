using Compze.DependencyInjection;
using Compze.Must;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Common.Teventive;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public partial class Given_a_memory_image_state_store_stored_in_files
{
   int VocabVersion => Reader.Get<StoredVocab>(VocabId).Version;

   ///<summary>Changes the vocab's meaning in a unit of work, and returns the version of the tevent it publishes.</summary>
   int ChangeVocabMeaning(string meaning) => Store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
   {
      var vocab = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId);
      var published = new PublishedTeventRecorder(vocab);
      vocab.ChangeMeaning(meaning);
      return published.All.Single().Tevent.TaggregateVersion;
   });

   StorageChanges LoadFilesAgain() => Store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   ///<summary>Writes the vocab's file, before the store first loads, or behind it, as another program does.</summary>
   void WriteVocabFile(string text)
   {
      Directory.CreateDirectory(Path.GetDirectoryName(DefaultVocabPath)!);
      File.WriteAllText(DefaultVocabPath, text);
   }

   void WriteVocabFileWithVersion(string versionJson) =>
      WriteVocabFile($$"""{"$version": {{versionJson}}, "Id": "{{VocabId.Value}}", "Question": "taberu", "Meaning": "to eat"}""");

   ///<summary>The message of the exception the store's first load, at its first use, throws.</summary>
   string GetLoadFailure() => Invoking(() => Reader.Get<StoredVocab>(VocabId)).Must().Throw<InvalidOperationException>().Which.Message;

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
            [PCT] public void the_file_holds_version_3() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabFileText(VocabId, "taberu", "to dine", version: 3));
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
            //Formatted differently too, so that the file's length differs: with the length and the last write time it had, the load would take it for unchanged.
            WriteVocabFile(TaggregateFileTexts.SerializeWithAlternateFormatting(new StoredVocabSnapshot(VocabId, "taberu", "to eat"), version: 1));
            _changes = LoadFilesAgain();
         }

         [PCT] public void the_vocab_is_at_the_version_its_file_holds() => VocabVersion.Must().Be(1);
         [PCT] public void the_store_reports_the_vocab_changed() => _changes.Changed.Must().SequenceEqual([VocabId]);
      }
   }

   public class whose_vocab_file_was_written_before_files_held_the_version : Given_a_memory_image_state_store_stored_in_files
   {
      public whose_vocab_file_was_written_before_files_held_the_version() =>
         WriteVocabFile(TaggregateFileTexts.GetFileTextWithoutVersion(new StoredVocabSnapshot(VocabId, "taberu", "to eat")));

      [PCT] public void the_store_has_the_vocab() => Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      [PCT] public void the_vocab_is_at_version_1() => VocabVersion.Must().Be(1);

      public class and_a_unit_of_work_changes_its_meaning : whose_vocab_file_was_written_before_files_held_the_version
      {
         public and_a_unit_of_work_changes_its_meaning() => ChangeVocabMeaning("to dine");

         [PCT] public void the_file_holds_the_new_meaning_and_version_2() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabFileText(VocabId, "taberu", "to dine", version: 2));
      }

      public class and_the_store_writes_every_taggregate_anew : whose_vocab_file_was_written_before_files_held_the_version
      {
         public and_the_store_writes_every_taggregate_anew() => Store.RootResolver.Resolve<IMemoryImageStateStore>().WriteAllToStorage();

         [PCT] public void the_file_holds_the_vocabs_snapshot_and_version_1() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabFileText(VocabId, "taberu", "to eat", version: 1));
      }
   }

   public class whose_vocab_file_holds_a_version_that_is_a_string : Given_a_memory_image_state_store_stored_in_files
   {
      public whose_vocab_file_holds_a_version_that_is_a_string() => WriteVocabFileWithVersion("\"2\"");

      [PCT] public void the_load_fails_naming_the_file_and_the_member() => GetLoadFailure().Must().Contain(DefaultVocabPath).Contain("$version");
   }

   public class whose_vocab_file_holds_a_version_that_is_a_fraction : Given_a_memory_image_state_store_stored_in_files
   {
      public whose_vocab_file_holds_a_version_that_is_a_fraction() => WriteVocabFileWithVersion("1.5");

      [PCT] public void the_load_fails_naming_the_file_and_the_member() => GetLoadFailure().Must().Contain(DefaultVocabPath).Contain("$version");
   }

   public class whose_vocab_file_holds_version_0 : Given_a_memory_image_state_store_stored_in_files
   {
      public whose_vocab_file_holds_version_0() => WriteVocabFileWithVersion("0");

      [PCT] public void the_load_fails_naming_the_file_and_the_version() => GetLoadFailure().Must().Contain(DefaultVocabPath).Contain("version 0");
   }
}
