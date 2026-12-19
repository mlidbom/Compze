using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping tagged notes in JSON files, in a fresh folder of its own, after a unit of work adds a note whose<br/>
/// snapshot holds its tags, red and green, as an <see cref="ImmutableValueEqualityList{T}"/> declared as the type itself, as a consumer declares<br/>
/// one, and, to show that the serializer loses nothing even so, as one declared as an <see cref="IReadOnlyList{T}"/>, which hides its equality.<br/>
/// Each store started is a container of its own on the same folder, as each start of an application is.</summary>
public class Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_adds_a_note_tagged_red_and_green : UniversalTestBase
{
   static readonly ImmutableValueEqualityList<string> RedAndGreen = ["red", "green"];

   readonly List<IDependencyInjectionContainer> _containers = [];
   readonly DirectoryInfo _folder = TestProcessDirectory.NotYetCreatedDirectoryIn("compze-state-store-of-tagged-notes");
   IDependencyInjectionContainer _store;

   EntityId NoteId { get; } = new(Guid.NewGuid());

   ///<summary>The note's file: &lt;first two hex digits of the id&gt;/&lt;id&gt;.json under the notes folder.</summary>
   string NoteFile => Path.Combine(_folder.FullName, "notes", NoteId.Value.ToString("N")[..2], $"{NoteId.Value}.json");

   ITaggregateStoreReader Reader => _store.RootResolver.Resolve<ITaggregateStoreReader>();

   StoredTaggedNote Note => Reader.Get<StoredTaggedNote>(NoteId);

   public Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_adds_a_note_tagged_red_and_green()
   {
      _store = StartAStore();
      _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => StoredTaggedNote.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), NoteId, RedAndGreen));
   }

   ///<summary>Disposes the store started last, as a process does as it ends, and starts another on the folder, as the next process does: one<br/>
   /// memory image at a time uses a store's files.</summary>
   async Task StartAnotherStoreAsync()
   {
      _containers.Remove(_store);
      await _store.StopTheEngineAndDisposeAsync();
      _store = StartAStore();
   }

   IDependencyInjectionContainer StartAStore()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer()
             .MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredTaggedNote(dependencies))
                                                  .StoredInJsonFiles(_folder, files => files.FolderOf<StoredTaggedNote>("notes")));
      builder.Registrar.LocalTessagingEngine(_ => {});
      var container = builder.Build();
      _containers.Add(container);
      return container;
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var container in _containers) await container.StopTheEngineAndDisposeAsync();
      if(_folder.Exists) _folder.Delete(recursive: true);
   }

   [PCT] public void the_notes_file_holds_the_tags_declared_as_the_type_itself_as_a_json_array_and_those_declared_as_an_IReadOnlyList_beside_the_type_id_of_an_immutable_value_equality_list_of_strings() =>
      File.ReadAllText(NoteFile).Must().Be($$"""
                                             {
                                               "Id": "{{NoteId.Value}}",
                                               "Tags": [
                                                 "red",
                                                 "green"
                                               ],
                                               "TagsDeclaredAsAReadOnlyList": {
                                                 "$type": "b98d0d3f-b61f-4371-b5da-9d77d0c439ae[[System.String, System.Private.CoreLib]], 0",
                                                 "$values": [
                                                   "red",
                                                   "green"
                                                 ]
                                               }
                                             }
                                             """);

   public class and_another_store_is_started_on_the_folder : Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_adds_a_note_tagged_red_and_green
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartAnotherStoreAsync();
      }

      [PCT] public void the_tags_declared_as_the_type_itself_equal_an_immutable_value_equality_list_of_red_and_green() => Note.Tags.Must().Be(RedAndGreen);

      [PCT] public void the_serializer_lost_nothing_of_the_tags_declared_as_an_IReadOnlyList_which_are_still_an_immutable_value_equality_list() => Note.TagsDeclaredAsAReadOnlyList.Must().BeExactType<ImmutableValueEqualityList<string>>();

      [PCT] public void the_tags_declared_as_an_IReadOnlyList_still_equal_an_immutable_value_equality_list_of_red_and_green() => Note.TagsDeclaredAsAReadOnlyList.Must().Be(RedAndGreen);
   }
}
