using System.Collections.Frozen;
using System.Collections.ObjectModel;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Serialization;

///<summary>A memory image state store keeping <see cref="BookPile"/>s in JSON files, after a unit of work piles up Dune, Emma and Ulysses, from<br/>
/// the bottom up: the pile's snapshot holds the titles in each collection of <see cref="PiledTitles"/>, which System.Text.Json writes, but<br/>
/// can't read back as they were by adding the items one by one to an empty one. Each store started is a container of its own on the same<br/>
/// folder, as each start of an application is.</summary>
public class Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_piles_up_books : UniversalTestBase
{
   static readonly string[] TitlesFromTheBottomUp = ["Dune", "Emma", "Ulysses"];
   static readonly string[] TitlesFromTheTopDown = ["Ulysses", "Emma", "Dune"];

   readonly TemporaryDirectory _folder = new();
   readonly EntityId _pileId = EntityId.New();
   IDependencyInjectionContainer _store;

   public Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_piles_up_books()
   {
      _store = StartAStore();
      _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => BookPile.PileUp(unitOfWork.Resolve<ITaggregateStoreUpdater>(), _pileId, TitlesFromTheBottomUp));
   }

   ///<summary>The pile's file: &lt;first two hex digits of the id&gt;/&lt;id&gt;.json under the piles folder.</summary>
   string ThePilesFile => Path.Combine(_folder.Directory.FullName, "piles", _pileId.Value.ToString("N")[..2], $"{_pileId.Value}.json");

   PiledTitles TheTitles => _store.RootResolver.Resolve<ITaggregateStoreReader>().Get<BookPile>(_pileId).Titles;

   IDependencyInjectionContainer StartAStore()
   {
      var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
      builder.Registrar.RequireIntegrationTestTypeMappings()
             .SystemTextJsonTaggregateSnapshotSerializer()
             .LocalTessagingEngine(_ => {})
             .MemoryImageStateStore(store => store.Taggregate(dependencies => new BookPile(dependencies))
                                                  .StoredInJsonFiles(_folder.Directory, files => files.FolderOf<BookPile>("piles")));
      return builder.Build();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _store.StopTheEngineAndDisposeAsync();
      _folder.Dispose();
   }

   [XF] public void the_piles_file_holds_each_collection_as_the_json_array_of_its_items_in_the_order_it_enumerates_them_so_each_stack_top_first() =>
      File.ReadAllText(ThePilesFile).Must().Be($$"""
                                                 {
                                                   "Id": "{{_pileId.Value}}",
                                                   "Titles": {
                                                     "InAReadOnlyCollection": [
                                                       "Dune",
                                                       "Emma",
                                                       "Ulysses"
                                                     ],
                                                     "InAReadOnlyCollectionDeclaredAsAnIReadOnlyList": {
                                                       "$type": "System.Collections.ObjectModel.ReadOnlyCollection`1[[System.String, System.Private.CoreLib]], System.Private.CoreLib",
                                                       "$values": [
                                                         "Dune",
                                                         "Emma",
                                                         "Ulysses"
                                                       ]
                                                     },
                                                     "AsNovelsInAReadOnlyCollectionOfBooks": [
                                                       {
                                                         "$type": "8c15b623-a7af-4799-8951-df451a9c0374, 0",
                                                         "Title": "Dune"
                                                       },
                                                       {
                                                         "$type": "8c15b623-a7af-4799-8951-df451a9c0374, 0",
                                                         "Title": "Emma"
                                                       },
                                                       {
                                                         "$type": "8c15b623-a7af-4799-8951-df451a9c0374, 0",
                                                         "Title": "Ulysses"
                                                       }
                                                     ],
                                                     "InAReadOnlyObservableCollection": [
                                                       "Dune",
                                                       "Emma",
                                                       "Ulysses"
                                                     ],
                                                     "InAReadOnlySet": [
                                                       "Dune",
                                                       "Emma",
                                                       "Ulysses"
                                                     ],
                                                     "PositionsFromTheBottomInAReadOnlyDictionary": {
                                                       "Dune": 0,
                                                       "Emma": 1,
                                                       "Ulysses": 2
                                                     },
                                                     "PositionsFromTheBottomInAReadOnlyDictionaryDeclaredAsAnIReadOnlyDictionary": {
                                                       "$type": "System.Collections.ObjectModel.ReadOnlyDictionary`2[[System.String, System.Private.CoreLib],[System.Int32, System.Private.CoreLib]], System.Private.CoreLib",
                                                       "Dune": 0,
                                                       "Emma": 1,
                                                       "Ulysses": 2
                                                     },
                                                     "InAConcurrentBag": [
                                                       "Ulysses",
                                                       "Emma",
                                                       "Dune"
                                                     ],
                                                     "InAStack": [
                                                       "Ulysses",
                                                       "Emma",
                                                       "Dune"
                                                     ],
                                                     "InAnImmutableStack": [
                                                       "Ulysses",
                                                       "Emma",
                                                       "Dune"
                                                     ],
                                                     "InAConcurrentStack": [
                                                       "Ulysses",
                                                       "Emma",
                                                       "Dune"
                                                     ]
                                                   },
                                                   "Favourites": []
                                                 }
                                                 """);

   public class when_a_unit_of_work_marks_favourites_held_in_a_FrozenSet : Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_piles_up_books
   {
      static readonly string[] FavouriteTitles = ["Dune"];

      readonly Exception _failure;

      public when_a_unit_of_work_marks_favourites_held_in_a_FrozenSet() =>
         _failure = Invoking(() => _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ITaggregateStoreUpdater>()
                                                                                                 .GetForUpdate<BookPile>(_pileId)
                                                                                                 .MarkFavourites(FavouriteTitles.ToFrozenSet())))
                   .Must().Throw<Exception>().Which;

      [XF] public void the_unit_of_work_fails_naming_the_path_of_the_member_holding_the_FrozenSet() => _failure.Message.Must().Contain("Path '$.Favourites'");

      [XF] public void the_unit_of_work_fails_saying_to_store_the_items_of_the_FrozenSet_instead() => _failure.Message.Must().Contain("Store its items instead");
   }

   public class and_another_store_is_started_on_the_folder : Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_piles_up_books
   {
      ///<summary>Disposes the store started first, as a process does as it ends, and starts another on the folder, as the next process does:<br/>
      /// one memory image at a time uses a store's files.</summary>
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _store.StopTheEngineAndDisposeAsync();
         _store = StartAStore();
      }

      [XF] public void the_titles_in_a_ReadOnlyCollection_read_back_as_a_ReadOnlyCollection_of_them_from_the_bottom_up() =>
         TheTitles.InAReadOnlyCollection.Must().SequenceEqual(TitlesFromTheBottomUp);

      [XF] public void the_titles_in_a_ReadOnlyCollection_declared_as_an_IReadOnlyList_read_back_as_a_ReadOnlyCollection_of_them_from_the_bottom_up() =>
         TheTitles.InAReadOnlyCollectionDeclaredAsAnIReadOnlyList.Must().Satisfy(it => it is ReadOnlyCollection<string> and ["Dune", "Emma", "Ulysses"]);

      [XF] public void the_novels_in_a_ReadOnlyCollection_of_books_read_back_as_novels_from_the_bottom_up() =>
         TheTitles.AsNovelsInAReadOnlyCollectionOfBooks.Must().Satisfy(it => it is [Novel { Title: "Dune" }, Novel { Title: "Emma" }, Novel { Title: "Ulysses" }]);

      [XF] public void the_titles_in_a_ReadOnlyObservableCollection_read_back_as_a_ReadOnlyObservableCollection_of_them_from_the_bottom_up() =>
         TheTitles.InAReadOnlyObservableCollection.Must().SequenceEqual(TitlesFromTheBottomUp);

      [XF] public void the_titles_in_a_ReadOnlySet_read_back_as_a_ReadOnlySet_of_them() =>
         TheTitles.InAReadOnlySet.Must().Satisfy(it => it.SetEquals(TitlesFromTheBottomUp));

      [XF] public void the_positions_in_a_ReadOnlyDictionary_read_back_as_a_ReadOnlyDictionary_of_them() =>
         TheTitles.PositionsFromTheBottomInAReadOnlyDictionary.Must().Satisfy(it => it is { Count: 3 } && it["Dune"] == 0 && it["Emma"] == 1 && it["Ulysses"] == 2);

      [XF] public void the_positions_in_a_ReadOnlyDictionary_declared_as_an_IReadOnlyDictionary_read_back_as_a_ReadOnlyDictionary_of_them() =>
         TheTitles.PositionsFromTheBottomInAReadOnlyDictionaryDeclaredAsAnIReadOnlyDictionary
                  .Must().Satisfy(it => it is ReadOnlyDictionary<string, int> { Count: 3 } && it["Dune"] == 0 && it["Emma"] == 1 && it["Ulysses"] == 2);

      [XF] public void the_titles_in_a_ConcurrentBag_read_back_as_a_ConcurrentBag_of_them() =>
         TheTitles.InAConcurrentBag.Must().Satisfy(it => it.Count == 3 && it.ToHashSet().SetEquals(TitlesFromTheBottomUp));

      [XF] public void the_titles_in_a_Stack_read_back_as_a_Stack_with_the_title_piled_last_on_top() =>
         TheTitles.InAStack.Must().SequenceEqual(TitlesFromTheTopDown);

      [XF] public void the_titles_in_an_ImmutableStack_read_back_as_an_ImmutableStack_with_the_title_piled_last_on_top() =>
         TheTitles.InAnImmutableStack.Must().SequenceEqual(TitlesFromTheTopDown);

      [XF] public void the_titles_in_a_ConcurrentStack_read_back_as_a_ConcurrentStack_with_the_title_piled_last_on_top() =>
         TheTitles.InAConcurrentStack.Must().SequenceEqual(TitlesFromTheTopDown);
   }
}
