using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb;
using Compze.Must;
using Compze.SerializedData;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.TeventStoreAndDocumentDb;

///<summary>The build of version 0 stores a receipt book in its tevent store, as the tevents that created it and added each receipt, and a<br/>
/// receipt in its document db: each receipt with the members that version 1 renamed under their names of version 0.</summary>
public class Given_a_tevent_store_and_a_document_db_stored_by_the_build_of_version_0 : ApplicationDomainDatabase
{
   ///<summary>The key of the receipt the document db stores.</summary>
   protected const string DocumentKey = "the-refused-receipt";

   ///<summary>The receipt the document db stores, as the build of version 1 has it.</summary>
   protected static Receipt DocumentReceipt => Receipts[1];

   protected override async Task InitializeAsyncInternal()
   {
      var build0 = CreateTeventStoreAndDocumentDb(0);
      build0.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         ReceiptBookAsOfVersion0.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), BookId, Receipts);
         unitOfWork.Resolve<IDocumentDbUpdater>().Save(DocumentKey, DocumentReceipt.AsOfVersion0());
      });
      await EndAsync(build0);
   }

   [PCT] public void the_tevents_store_the_receipts_members_under_their_names_of_version_0() =>
      GetStoredTevents().Count(it => it.Contains("\"WhyRefused\"", StringComparison.Ordinal)).Must().Be(Receipts.Count);

   [PCT] public void the_document_stores_the_receipts_members_under_their_names_of_version_0() => GetStoredDocuments().Single().Must().Contain("\"WhyRefused\"");

   [PCT] public async Task the_build_of_version_1_rejects_the_database() =>
      (await GetRejectionAsync(() => Task.FromResult(GetBookReceipts(CreateTeventStoreAndDocumentDb(1)))))!.Message.Must().Contain("Run the application's migration");

   ///<summary>The receipts of the book that <paramref name="build1"/>, a container of the build of version 1, reads from its tevent store.</summary>
   protected IReadOnlyList<Receipt> GetBookReceipts(IDependencyInjectionContainer build1)
   {
      IReadOnlyList<Receipt> receipts = null!;
      build1.ScopeFactory.ExecuteUnitOfWork(unitOfWork => receipts = unitOfWork.Resolve<ITaggregateStoreReader>().Get<ReceiptBook>(BookId).Receipts);
      return receipts;
   }

   public class after_the_migration_program_migrates_the_database : Given_a_tevent_store_and_a_document_db_stored_by_the_build_of_version_0
   {
      SerializedDataMigrationResult _migration = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _migration = await CreateMigrator(configureServices: it => it.ConfigureTeventStoreSqlLayer().ConfigureDocumentDbSqlLayer()).MigrateAsync();
      }

      [PCT] public void it_rewrote_the_books_tevents_and_the_document() => _migration.RewrittenValueCount.Must().Be(1L + Receipts.Count + 1L);

      [PCT] public void the_tevents_store_the_receipts_members_under_their_names_of_version_1() =>
         GetStoredTevents().Count(it => it.Contains("\"RefusalReason\"", StringComparison.Ordinal)).Must().Be(Receipts.Count);

      [PCT] public void the_tevents_no_longer_store_their_names_of_version_0() => GetStoredTevents().Count(it => it.Contains("\"WhyRefused\"", StringComparison.Ordinal)).Must().Be(0);

      [PCT] public void the_document_stores_the_receipts_members_under_their_names_of_version_1() => GetStoredDocuments().Single().Must().Contain("\"RefusalReason\"");

      [PCT] public void the_document_no_longer_stores_their_names_of_version_0() => GetStoredDocuments().Single().Must().NotContain("\"WhyRefused\"");

      public class and_the_build_of_version_1_reads_the_book_and_the_document : after_the_migration_program_migrates_the_database
      {
         IReadOnlyList<Receipt> _bookReceipts = null!;
         Receipt _storedReceipt = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            var build1 = CreateTeventStoreAndDocumentDb(1);
            _bookReceipts = GetBookReceipts(build1);
            build1.ScopeFactory.ExecuteUnitOfWork(unitOfWork => _storedReceipt = unitOfWork.Resolve<IDocumentDbReader>().Get<Receipt>(DocumentKey));
         }

         [PCT] public void the_book_has_the_receipts() => _bookReceipts.Must().SequenceEqual(Receipts);

         [PCT] public void the_document_db_has_the_receipt() => _storedReceipt.Must().Be(DocumentReceipt);
      }
   }
}
