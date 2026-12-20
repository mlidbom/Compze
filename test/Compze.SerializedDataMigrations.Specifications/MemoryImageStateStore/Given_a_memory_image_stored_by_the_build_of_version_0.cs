using Compze.DependencyInjection;
using Compze.Must;
using Compze.SerializedData;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.MemoryImageStateStore;

///<summary>A memory image of the build of version 0 stores a receipt book, whose receipts have the members that version 1 renamed under<br/>
/// their names of version 0. A second start of the build loads it, and stores a MemoryPack load cache of it.</summary>
public class Given_a_memory_image_stored_by_the_build_of_version_0 : ApplicationDomainDatabase
{
   protected DirectoryInfo LoadCache { get; }  = TestProcessDirectory.GetUnusedSubdirectoryPath("compze-migrated-memory-image-cache");

   protected override async Task InitializeAsyncInternal()
   {
      var firstStart = CreateMemoryImage(0, LoadCache);
      StoreBook(firstStart, version: 0);
      await EndAsync(firstStart);
      var secondStart = CreateMemoryImage(0, LoadCache);
      secondStart.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      await EndAsync(secondStart);
   }

   protected override async Task DisposeAsyncInternal()
   {
      await base.DisposeAsyncInternal();
      if(Directory.Exists(LoadCache.FullName)) Directory.Delete(LoadCache.FullName, recursive: true);
   }

   [PCT] public void the_snapshot_stores_the_receipts_members_under_their_names_of_version_0() => GetStoredSnapshot().Must().Contain("\"WhyRefused\"");

   [PCT] public async Task a_memory_image_of_the_build_of_version_1_rejects_the_database() =>
      (await GetRejectionAsync(() => Task.FromResult(GetReceipts(CreateMemoryImage(1)))))!.Message.Must().Contain("Run the application's migration");

   public class after_the_migration_program_migrates_the_database : Given_a_memory_image_stored_by_the_build_of_version_0
   {
      SerializedDataMigrationResult _migration = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _migration = await CreateMigrator().MigrateAsync();
      }

      [PCT] public void it_rewrote_the_books_snapshot() => _migration.RewrittenValueCount.Must().Be(1L);

      [PCT] public void the_snapshot_stores_the_receipts_members_under_their_names_of_version_1() => GetStoredSnapshot().Must().Contain("\"RefusalReason\"");

      [PCT] public void the_snapshot_no_longer_stores_their_names_of_version_0() => GetStoredSnapshot().Must().NotContain("\"WhyRefused\"");

      public class and_a_memory_image_of_the_build_of_version_1_starts_from_the_load_cache_stored_before_it : after_the_migration_program_migrates_the_database
      {
         IReadOnlyList<Receipt> _receipts = null!;
         int _snapshotRowReadCount;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            ReceiptBookSnapshot.ResetJsonReadCount(BookId);
            _receipts = GetReceipts(CreateMemoryImage(1, LoadCache));
            _snapshotRowReadCount = ReceiptBookSnapshot.GetJsonReadCount(BookId);
         }

         [PCT] public void it_has_the_receipts() => _receipts.Must().SequenceEqual(Receipts);

         [PCT] public void it_reads_the_books_migrated_snapshot_from_its_row_not_the_cache() => _snapshotRowReadCount.Must().Be(1);
      }
   }
}
