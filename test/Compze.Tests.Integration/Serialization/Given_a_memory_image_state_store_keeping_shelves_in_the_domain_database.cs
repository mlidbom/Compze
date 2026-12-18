using Compze.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Serialization;

///<summary>A memory image state store keeping <see cref="Shelf"/>s in the rows of a domain database of the current test's persistence layer:<br/>
/// each row holds a shelf's snapshot, whose <see cref="ShelfContents"/> are collections declared as the BCL's collection interfaces.</summary>
public class Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database : Given_a_memory_image_state_store_kept_in_the_domain_database
{
   const string TheTable = "MemoryImageStateStoreTaggregate";

   ///<summary>The GUID that <see cref="Crate{T}"/>, a collection of the consumer's own, is mapped to.</summary>
   internal const string CrateTypeGuid = "aba0acb8-076d-4d3e-b0b3-6be7c39745e5";

   protected EntityId ShelfId { get; } = EntityId.New();

   protected Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database()
      : base(TestDatabaseSchemas.SetUpByThePool, store => store.Taggregate(dependencies => new Shelf(dependencies))
                                                               .StoredInTheDomainDatabase(rows => rows.ClassNamed<Shelf>("shelf"))) {}

   private protected void StockTheShelf(ShelfContents contents) => InUnitOfWorkOf(TheMemoryImage, taggregates => Shelf.Stock(taggregates, ShelfId, contents));

   ///<summary>What the shelf holds in the next memory image, which reads it from its row.</summary>
   private protected async Task<ShelfContents> TheShelfInTheNextMemoryImageAsync() => ReaderOf(await TheNextMemoryImageAsync()).Get<Shelf>(ShelfId).Contents;

   ///<summary>The snapshot the shelf's row holds, as another program reads it.</summary>
   protected string SnapshotInTheShelfsRow() => (string)OnTheDatabase($"SELECT Snapshot FROM {TheTable} WHERE Id = @id", ("@id", ShelfId.Value))!;

   ///<summary>Writes <paramref name="snapshot"/> to the shelf's row, as another program does: as a version of Compze that wrote it otherwise.</summary>
   protected void WriteToTheShelfsRow(string snapshot) => OnTheDatabase($"UPDATE {TheTable} SET Snapshot = @snapshot WHERE Id = @id", ("@id", ShelfId.Value), ("@snapshot", snapshot));

   ///<summary>Runs <paramref name="sql"/>, with <paramref name="parameters"/>, on a session of its own, and returns the first column of its first row,<br/>
   /// if any.</summary>
   object? OnTheDatabase(string sql, params (string Name, object Value)[] parameters)
   {
      using var session = ReservedDatabase.OpenASessionOfItsOwn();
      using var command = session.CreateCommand();
      command.CommandText = sql;
      foreach(var (name, value) in parameters)
      {
         var parameter = command.CreateParameter();
         parameter.ParameterName = name;
         parameter.Value = value;
         command.Parameters.Add(parameter);
      }

      return command.ExecuteScalar();
   }

   public class after_a_unit_of_work_stocks_a_shelf_with_lists_sets_and_dictionaries_of_types_no_type_mapper_maps : Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database
   {
      public after_a_unit_of_work_stocks_a_shelf_with_lists_sets_and_dictionaries_of_types_no_type_mapper_maps()
      {
         List<Colour> colours = [Colour.Red, Colour.Blue];
         StockTheShelf(new ShelfContents
                       {
                          Colours = [..colours],
                          Labels = new List<Label> { new() { Text = "fragile" } },
                          ColoursOnSale = new HashSet<Colour> { Colour.Green },
                          LabelsByColour = new Dictionary<Colour, Label> { [Colour.Red] = new() { Text = "hot" } }
                       });
      }

      [PCT] public void the_row_holds_no_type_id() => SnapshotInTheShelfsRow().Must().Satisfy(it => !it.Contains("$type", StringComparison.Ordinal));

      [PCT] public async Task the_next_memory_image_reads_the_colours_a_collection_expression_made_back_as_a_list_of_them() =>
         (await TheShelfInTheNextMemoryImageAsync()).Colours.Must().Satisfy(it => it is List<Colour> and [Colour.Red, Colour.Blue]);

      [PCT] public async Task the_next_memory_image_reads_the_list_of_labels_back_as_a_list_of_them() =>
         (await TheShelfInTheNextMemoryImageAsync()).Labels.Must().Satisfy(it => it is List<Label> and [{ Text: "fragile" }]);

      [PCT] public async Task the_next_memory_image_reads_the_set_of_colours_back_as_a_set_of_them() =>
         (await TheShelfInTheNextMemoryImageAsync()).ColoursOnSale.Must().Satisfy(it => it is HashSet<Colour> { Count: 1 } && it.Contains(Colour.Green));

      [PCT] public async Task the_next_memory_image_reads_the_dictionary_of_labels_by_colour_back_as_such_a_dictionary() =>
         (await TheShelfInTheNextMemoryImageAsync()).LabelsByColour.Must().Satisfy(it => it is Dictionary<Colour, Label> { Count: 1 } && it[Colour.Red].Text == "hot");
   }

   public class after_a_unit_of_work_stocks_a_shelf_with_nothing_so_that_each_collection_is_the_empty_collection_expression : Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database
   {
      public after_a_unit_of_work_stocks_a_shelf_with_nothing_so_that_each_collection_is_the_empty_collection_expression() => StockTheShelf(new ShelfContents());

      [PCT] public void the_row_holds_no_type_id() => SnapshotInTheShelfsRow().Must().Satisfy(it => !it.Contains("$type", StringComparison.Ordinal));

      [PCT] public async Task the_next_memory_image_reads_the_colours_back_as_an_empty_list_of_them() =>
         (await TheShelfInTheNextMemoryImageAsync()).Colours.Must().Satisfy(it => it is List<Colour> { Count: 0 });
   }

   public class after_a_unit_of_work_stocks_a_shelf_with_novels_a_collection_expression_made_as_its_books : Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database
   {
      public after_a_unit_of_work_stocks_a_shelf_with_novels_a_collection_expression_made_as_its_books()
      {
         IReadOnlyList<Novel> novels = [new() { Title = "Dune" }];
         StockTheShelf(new ShelfContents { Books = novels });
      }

      [PCT] public async Task the_next_memory_image_reads_each_book_back_as_a_novel() =>
         (await TheShelfInTheNextMemoryImageAsync()).Books.Must().Satisfy(it => it is [Novel { Title: "Dune" }]);
   }

   public class after_a_unit_of_work_stocks_a_shelf_with_a_crate_of_titles : Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database
   {
      public after_a_unit_of_work_stocks_a_shelf_with_a_crate_of_titles() => StockTheShelf(new ShelfContents { TitlesInACrate = new Crate<string> { "Dune" } });

      [PCT] public void the_row_holds_the_type_id_of_the_crate() => SnapshotInTheShelfsRow().Must().Contain(CrateTypeGuid);

      [PCT] public async Task the_next_memory_image_reads_it_back_as_a_crate_of_titles() =>
         (await TheShelfInTheNextMemoryImageAsync()).TitlesInACrate.Must().Satisfy(it => it is Crate<string> and ["Dune"]);
   }

   public class when_a_unit_of_work_stocks_a_shelf_with_a_crate_of_colours_which_no_type_mapper_maps : Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database
   {
      readonly Exception _failure;

      public when_a_unit_of_work_stocks_a_shelf_with_a_crate_of_colours_which_no_type_mapper_maps() =>
         _failure = Invoking(() => StockTheShelf(new ShelfContents { ColoursInACrate = new Crate<Colour> { Colour.Red } })).Must().Throw<Exception>().Which;

      [PCT] public void the_unit_of_work_fails_naming_the_colour_type_and_its_assembly() =>
         _failure.Message.Must().Satisfy(it => it.Contains(typeof(Colour).FullName!, StringComparison.Ordinal) && it.Contains(typeof(Colour).Assembly.GetName().Name!, StringComparison.Ordinal));

      [PCT] public async Task the_next_memory_image_has_no_shelf() => ReaderOf(await TheNextMemoryImageAsync()).TryGet<Shelf>(ShelfId, out _).Must().BeFalse();
   }

   public class whose_row_holds_each_list_set_and_dictionary_with_its_type_id_as_compze_wrote_them_before : Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database
   {
      public whose_row_holds_each_list_set_and_dictionary_with_its_type_id_as_compze_wrote_them_before()
      {
         StockTheShelf(new ShelfContents());
         WriteToTheShelfsRow($$"""
                              {
                                "Id": "{{ShelfId.Value}}",
                                "Contents": {
                                  "Titles": {
                                    "$type": "System.Collections.Generic.List`1[[System.String, System.Private.CoreLib]], System.Private.CoreLib",
                                    "$values": [ "Dune" ]
                                  },
                                  "Authors": {
                                    "$type": "System.Collections.Generic.HashSet`1[[System.String, System.Private.CoreLib]], System.Private.CoreLib",
                                    "$values": [ "Herbert" ]
                                  },
                                  "CopiesByTitle": {
                                    "$type": "System.Collections.Generic.Dictionary`2[[System.String, System.Private.CoreLib],[System.Int32, System.Private.CoreLib]], System.Private.CoreLib",
                                    "Dune": 3
                                  }
                                }
                              }
                              """);
      }

      [PCT] public async Task the_next_memory_image_reads_the_titles_back_as_a_list_of_them() =>
         (await TheShelfInTheNextMemoryImageAsync()).Titles.Must().Satisfy(it => it is List<string> and ["Dune"]);

      [PCT] public async Task the_next_memory_image_reads_the_authors_back_as_a_set_of_them() =>
         (await TheShelfInTheNextMemoryImageAsync()).Authors.Must().Satisfy(it => it is HashSet<string> { Count: 1 } && it.Contains("Herbert"));

      [PCT] public async Task the_next_memory_image_reads_the_copies_by_title_back_as_a_dictionary_of_them() =>
         (await TheShelfInTheNextMemoryImageAsync()).CopiesByTitle.Must().Satisfy(it => it is Dictionary<string, int> { Count: 1 } && it["Dune"] == 3);
   }
}
