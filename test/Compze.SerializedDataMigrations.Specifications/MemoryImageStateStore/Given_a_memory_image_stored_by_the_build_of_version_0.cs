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
public class Given_a_memory_image_stored_by_the_build_of_version_0 : AnApplicationsDomainDatabase
{
   protected DirectoryInfo LoadCache { get; }  = TestProcessDirectory.NotYetCreatedDirectoryIn("compze-migrated-memory-image-cache");

   protected override async Task InitializeAsyncInternal()
   {
      var firstStart = AMemoryImageOfTheBuild(0, LoadCache);
      StoreTheBookIn(firstStart, version: 0);
      await EndAsync(firstStart);
      var secondStart = AMemoryImageOfTheBuild(0, LoadCache);
      secondStart.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      await EndAsync(secondStart);
   }

   ///<summary>The snapshot the book's row stores, as another program reads it.</summary>
   protected string TheStoredSnapshot()
   {
      using var session = TheDatabaseAsAnotherProgramReachesIt.OpenASessionOfItsOwn();
      using var command = session.CreateCommand();
      command.CommandText = "SELECT Snapshot FROM MemoryImageStateStoreTaggregate";
      return (string)command.ExecuteScalar()!;
   }

   protected override async Task DisposeAsyncInternal()
   {
      await base.DisposeAsyncInternal();
      if(Directory.Exists(LoadCache.FullName)) Directory.Delete(LoadCache.FullName, recursive: true);
   }

   [PCT] public void the_snapshot_stores_the_receipts_members_under_their_names_of_version_0() => TheStoredSnapshot().Must().Contain("\"WhyRefused\"");

   [PCT] public async Task a_memory_image_of_the_build_of_version_1_refuses_the_database() =>
      (await RefusalOfAsync(() => Task.FromResult(TheReceiptsIn(AMemoryImageOfTheBuild(1)))))!.Message.Must().Contain("Run the application's migration");

   public class after_the_migration_program_migrates_the_database : Given_a_memory_image_stored_by_the_build_of_version_0
   {
      SerializedDataMigrationResult _migration = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _migration = await TheMigrationProgramsMigrator().MigrateAsync();
      }

      [PCT] public void it_rewrote_the_books_snapshot() => _migration.RewrittenValueCount.Must().Be(1L);

      [PCT] public void the_snapshot_stores_the_receipts_members_under_their_names_of_version_1() => TheStoredSnapshot().Must().Contain("\"RefusalReason\"");

      [PCT] public void the_snapshot_no_longer_stores_their_names_of_version_0() => TheStoredSnapshot().Must().NotContain("\"WhyRefused\"");

      public class and_a_memory_image_of_the_build_of_version_1_starts_from_the_load_cache_stored_before_it : after_the_migration_program_migrates_the_database
      {
         IReadOnlyList<Receipt> _receipts = null!;
         int _timesTheSnapshotWasReadFromItsRow;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            ReceiptBookSnapshot.ForgetTheReadsOf(TheBooksId);
            _receipts = TheReceiptsIn(AMemoryImageOfTheBuild(1, LoadCache));
            _timesTheSnapshotWasReadFromItsRow = ReceiptBookSnapshot.TimesReadFromJson(TheBooksId);
         }

         [PCT] public void it_has_the_receipts() => _receipts.Must().SequenceEqual(TheReceipts);

         [PCT] public void it_reads_the_books_migrated_snapshot_from_its_row_not_the_cache() => _timesTheSnapshotWasReadFromItsRow.Must().Be(1);
      }
   }
}
