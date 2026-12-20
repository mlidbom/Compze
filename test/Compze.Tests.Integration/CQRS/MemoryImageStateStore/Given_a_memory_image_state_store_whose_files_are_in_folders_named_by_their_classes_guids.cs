using Compze.Abstractions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping vocabs, sentences and tagged notes in JSON files on a file system in memory: the vocabs in the<br/>
/// folder named by the GUID the type map maps their class to, declared with no name, the sentences in "sentences", and the tagged notes<br/>
/// as each nested class declares.</summary>
public abstract class Given_a_memory_image_state_store_whose_files_are_in_folders_named_by_their_classes_guids : UniversalTestBase
{
   ///<summary>The GUID that Compze.Tests.Integration's type mappings map <see cref="StoredVocab"/> to.</summary>
   const string StoredVocabsGuid = "449d8227-225b-4300-84bc-b6282b990af5";

   readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-state-store-files-in-memory", Guid.NewGuid().ToString("N")));
   readonly IDependencyInjectionContainer _store;

   protected Given_a_memory_image_state_store_whose_files_are_in_folders_named_by_their_classes_guids(Action<TaggregateFilesBuilder> declareTheTaggedNotesFolder)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                           .Taggregate(dependencies => new StoredSentence(dependencies))
                                                           .Taggregate(dependencies => new StoredTaggedNote(dependencies))
                                                           .StoredInJsonFiles(_folder, files =>
                                                            {
                                                               files.OnAFileSystemInMemory().FolderOf<StoredVocab>().FolderOf<StoredSentence>("sentences");
                                                               declareTheTaggedNotesFolder(files);
                                                            }));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _store = builder.Build();
   }

   EntityId VocabId { get; } = new(Guid.NewGuid());

   EntityId SentenceId { get; } = new(Guid.NewGuid());

   ITaggregateJsonFiles JsonFiles => _store.RootResolver.Resolve<ITaggregateJsonFiles>();

   IFileSystemInMemory Files => _store.RootResolver.Resolve<IFileSystemInMemory>();

   void InUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   protected override async Task DisposeAsyncInternal() => await _store.StopTheEngineAndDisposeAsync();

   public class whose_tagged_notes_are_in_a_folder_named_for_them_after_a_unit_of_work_adds_a_vocab_and_a_sentence
      : Given_a_memory_image_state_store_whose_files_are_in_folders_named_by_their_classes_guids
   {
      public whose_tagged_notes_are_in_a_folder_named_for_them_after_a_unit_of_work_adds_a_vocab_and_a_sentence()
         : base(files => files.FolderOf<StoredTaggedNote>("tagged-notes")) =>
         InUnitOfWork(taggregates =>
         {
            StoredVocab.Create(taggregates, VocabId, "taberu");
            StoredSentence.Create(taggregates, SentenceId, "pan wo taberu");
         });

      string TheVocabsFile => Path.Combine(_folder.FullName, StoredVocabsGuid, VocabId.Value.ToString("N")[..2], $"{VocabId.Value}.json");

      [PCT] public void the_vocabs_file_is_in_the_folder_named_by_the_guid_its_class_is_mapped_to() => JsonFiles.PathOf<StoredVocab>(VocabId).Must().Be(TheVocabsFile);
      [PCT] public void the_vocabs_file_is_written_there() => Files.Paths.Must().Satisfy(it => it.Contains(TheVocabsFile));
      [PCT] public void the_file_there_is_the_vocabs() => JsonFiles.TaggregateWhoseFileIs(TheVocabsFile)._assert().NotNull().Must().Satisfy(it => it.Class == typeof(StoredVocab) && it.Id == VocabId);

      [PCT] public void the_sentences_file_is_in_the_folder_named_for_them() =>
         JsonFiles.PathOf<StoredSentence>(SentenceId).Must().Be(Path.Combine(_folder.FullName, "sentences", SentenceId.Value.ToString("N")[..2], $"{SentenceId.Value}.json"));
   }

   public class whose_tagged_notes_folder_is_declared_with_no_name_though_their_class_is_mapped_to_no_guid
      : Given_a_memory_image_state_store_whose_files_are_in_folders_named_by_their_classes_guids
   {
      readonly string _theFirstUsesFailure;

      public whose_tagged_notes_folder_is_declared_with_no_name_though_their_class_is_mapped_to_no_guid() : base(files => files.FolderOf<StoredTaggedNote>()) =>
         _theFirstUsesFailure = Invoking(() => _store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage()).Must().Throw<Exception>().Which.GetBaseException().Message;

      [PCT] public void the_stores_first_use_fails_naming_the_tagged_note_class() => _theFirstUsesFailure.Must().Contain(typeof(StoredTaggedNote).FullName!);
      [PCT] public void the_failure_says_to_map_the_class() => _theFirstUsesFailure.Must().Contain($"map.Map<{nameof(StoredTaggedNote)}>");
      [PCT] public void the_failure_says_to_name_its_folder_instead() => _theFirstUsesFailure.Must().Contain($"FolderOf<{nameof(StoredTaggedNote)}>(");
   }
}
