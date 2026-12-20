using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.Rejections;

///<summary>A memory image of the build of version 0 stores a receipt book, and the migration program then migrates the database while<br/>
/// something is not as a migration needs it.</summary>
public abstract class A_migration_of_a_memory_image_stored_by_the_build_of_version_0 : ApplicationDomainDatabase
{
   protected InvalidOperationException? Rejection { get; private set; }

   ///<summary>The receipt book stored, as a memory image of the build of version 0 reads it after the rejection.</summary>
   protected IReadOnlyList<ReceiptAsOfVersion0>? RestoredBook { get; private set; }

   protected override async Task InitializeAsyncInternal()
   {
      var memoryImage = CreateMemoryImage(0);
      StoreBook(memoryImage, version: 0);
      Rejection = await GetRejectionAsync(() => MigrateStoredBookAsync(memoryImage));
      await EndAsync(memoryImage);
      RestoredBook = GetVersion0Receipts(CreateMemoryImage(0));
   }

   ///<summary>Has the migration program migrate the database, while <paramref name="memoryImage"/>, which stored the book, still runs.</summary>
   private protected abstract Task MigrateStoredBookAsync(IDependencyInjectionContainer memoryImage);

   ///<summary>Whether a memory image of the build of version 0 reads the book as it was stored, after the rejection.</summary>
   protected bool IsOriginalBookReadableByVersion0 => RestoredBook!.Select(receipt => receipt.AsOfVersion1()).SequenceEqual(Receipts);

   public class while_a_memory_image_holds_its_tables : A_migration_of_a_memory_image_stored_by_the_build_of_version_0
   {
      private protected override Task MigrateStoredBookAsync(IDependencyInjectionContainer memoryImage) => CreateMigrator().MigrateAsync();

      [PCT] public void the_rejection_says_the_memory_image_state_store_is_in_use() => Rejection!.Message.Must().Satisfy(it => it.Contains("memory image state store", StringComparison.Ordinal) && it.Contains("is in use", StringComparison.Ordinal));

      [PCT] public void a_memory_image_of_the_build_of_version_0_still_reads_the_book() => IsOriginalBookReadableByVersion0.Must().BeTrue();
   }

   public class whose_program_doesnt_map_the_books_taggregate_class : A_migration_of_a_memory_image_stored_by_the_build_of_version_0
   {
      private protected override async Task MigrateStoredBookAsync(IDependencyInjectionContainer memoryImage)
      {
         await EndAsync(memoryImage);
         await CreateMigrator(ApplicationBuilds.CreateTypeMap(ApplicationBuilds.Version1, excludedTypes: typeof(ReceiptBook))).MigrateAsync();
      }

      [PCT] public void the_rejection_says_the_type_map_doesnt_map_the_class_of_a_row() => Rejection!.Message.Must().Contain("type map doesn't map");

      [PCT] public void a_memory_image_of_the_build_of_version_0_still_reads_the_book() => IsOriginalBookReadableByVersion0.Must().BeTrue();
   }
}
