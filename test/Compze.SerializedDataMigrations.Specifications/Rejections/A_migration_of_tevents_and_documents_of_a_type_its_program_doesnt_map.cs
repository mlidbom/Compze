using Compze.DependencyInjection;
using Compze.DocumentDb;
using Compze.Must;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.Rejections;

///<summary>The build of version 0 stores a receipt book in its tevent store and a receipt in its document db, and the migration program, whose<br/>
/// type map leaves a type of them unmapped, migrates the database.</summary>
public abstract class A_migration_of_tevents_and_documents_of_a_type_its_program_doesnt_map : ApplicationDomainDatabase
{
   protected InvalidOperationException? Rejection { get; private set; }

   protected override async Task InitializeAsyncInternal()
   {
      var build0 = CreateTeventStoreAndDocumentDb(0);
      build0.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         ReceiptBookAsOfVersion0.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), BookId, Receipts);
         unitOfWork.Resolve<IDocumentDbUpdater>().Save("the-refused-receipt", Receipts[1].AsOfVersion0());
      });
      await EndAsync(build0);
      Rejection = await GetRejectionAsync(() => CreateMigrator(ApplicationBuilds.CreateTypeMap(ApplicationBuilds.Version1, excludedTypes: UnmappedType),
                                                                        configureServices: it => it.ConfigureTeventStoreSqlLayer().ConfigureDocumentDbSqlLayer())
                                              .MigrateAsync());
   }

   ///<summary>The type the program's type map leaves unmapped.</summary>
   private protected abstract Type UnmappedType { get; }

   ///<summary>Whether every value is stored as it was, after the rejection: the tevents that added the receipts and the document.</summary>
   protected bool IsStoredDataUnchanged =>
      GetStoredTevents().Count(it => it.Contains("\"WhyRefused\"", StringComparison.Ordinal)) == Receipts.Count
   && GetStoredDocuments().Single().Contains("\"WhyRefused\"", StringComparison.Ordinal);

   public class the_tevent_that_added_each_receipt : A_migration_of_tevents_and_documents_of_a_type_its_program_doesnt_map
   {
      private protected override Type UnmappedType => typeof(ReceiptBookTevent.ReceiptAdded);

      [PCT] public void the_rejection_says_the_tevent_store_persists_tevents_of_types_the_type_map_doesnt_map() =>
         Rejection!.Message.Must().Contain("The tevent store persists tevents of types that the type map doesn't map");

      [PCT] public void the_rejection_names_the_type_by_the_name_the_database_last_knew_it_by() => Rejection!.Message.Must().Contain(nameof(ReceiptBookTevent.ReceiptAddedAsOfVersion0));

      [PCT] public void nothing_is_rewritten() => IsStoredDataUnchanged.Must().BeTrue();
   }

   public class the_receipt_the_document_db_stores : A_migration_of_tevents_and_documents_of_a_type_its_program_doesnt_map
   {
      private protected override Type UnmappedType => typeof(Receipt);

      [PCT] public void the_rejection_says_the_document_db_stores_documents_of_types_the_type_map_doesnt_map() =>
         Rejection!.Message.Must().Contain("The document db stores documents of types that the type map doesn't map");

      [PCT] public void the_rejection_names_the_type_by_the_name_the_database_last_knew_it_by() => Rejection!.Message.Must().Contain(nameof(ReceiptAsOfVersion0));

      [PCT] public void nothing_is_rewritten() => IsStoredDataUnchanged.Must().BeTrue();
   }
}
