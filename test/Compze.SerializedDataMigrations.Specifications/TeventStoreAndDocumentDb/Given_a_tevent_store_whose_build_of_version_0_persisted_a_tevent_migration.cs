using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.SerializedData;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.Teventive.TeventStore.Refactoring.Migrations;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.TeventStoreAndDocumentDb;

///<summary>A receipt book was created by an earlier build, which noted each receipt in a <see cref="IReceiptBookTevent.ReceiptNoted"/>. The<br/>
/// build of version 0 replaced each with a <see cref="IReceiptBookTevent.ReceiptAddedAsOfVersion0"/>, in a tevent migration it persisted, and<br/>
/// the build of version 1, which no longer has the tevent it replaced, migrates the database.</summary>
public class Given_a_tevent_store_whose_build_of_version_0_persisted_a_tevent_migration : AnApplicationsDomainDatabase
{
   SerializedDataMigrationResult _migration = null!;
   IReadOnlyList<Receipt> _receiptsInTheBook = null!;

   protected override async Task InitializeAsyncInternal()
   {
      IReadOnlyList<ITeventMigration> migrations = [];
      var build0 = ATeventStoreAndADocumentDbOfTheBuild(0, () => migrations);
      build0.ExecuteUnitOfWork(unitOfWork => ReceiptBookAsOfVersion0.CreateNotingTheReceipts(unitOfWork.Resolve<ITaggregateStoreUpdater>(), TheBooksId, TheReceipts));
      migrations = [new ReplacingEachNotedReceiptWithAnAddedOne()];
      build0.ScopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ITeventStore>().PersistMigrations());
      await EndAsync(build0);

      _migration = await TheMigrationProgramsMigrator(alsoDeclaring: it => it.TheTeventStoresSqlLayer()).MigrateAsync();

      var build1 = ATeventStoreAndADocumentDbOfTheBuild(1);
      build1.ExecuteUnitOfWork(unitOfWork => _receiptsInTheBook = unitOfWork.Resolve<ITaggregateStoreReader>().Get<ReceiptBook>(TheBooksId).Receipts);
   }

   [PCT] public void the_migration_rewrote_the_tevents_the_store_reads() => _migration.RewrittenValueCount.Must().Be(1L + TheReceipts.Count);

   [PCT] public void they_store_the_receipts_members_under_their_names_of_version_1() =>
      TheStoredTevents().Count(it => it.Contains("\"RefusalReason\"", StringComparison.Ordinal)).Must().Be(TheReceipts.Count);

   [PCT] public void the_tevents_the_tevent_migration_replaced_still_store_them_under_their_names_of_version_0() =>
      TheStoredTevents().Count(it => it.Contains("\"WhyRefused\"", StringComparison.Ordinal)).Must().Be(TheReceipts.Count);

   [PCT] public void the_build_of_version_1_reads_the_book_with_the_receipts() => _receiptsInTheBook.Must().SequenceEqual(TheReceipts);

   ///<summary>The tevent migration of the build of version 0: replaces each <see cref="IReceiptBookTevent.ReceiptNoted"/> with a<br/>
   /// <see cref="IReceiptBookTevent.ReceiptAddedAsOfVersion0"/> of the same receipt.</summary>
   sealed class ReplacingEachNotedReceiptWithAnAddedOne() : TeventMigration<IReceiptBookTevent>(Guid.Parse("c3d4e5f6-a7b8-4c9d-8e0f-1a2b3c4d5e15"), "Replacing each noted receipt with an added one", "Each receipt that a book noted, it holds as added.")
   {
      public override ISingleTaggregateInstanceHandlingTeventMigrator CreateSingleTaggregateInstanceHandlingMigrator() => new Migrator();

      sealed class Migrator : ISingleTaggregateInstanceHandlingTeventMigrator
      {
         public void MigrateTevent(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent, ITeventModifier modifier)
         {
            if(wrappedTevent.Tevent is ReceiptBookTevent.ReceiptNoted noted)
               modifier.Replace(new ReceiptBookTevent<ReceiptBookTevent.ReceiptAddedAsOfVersion0>(new ReceiptBookTevent.ReceiptAddedAsOfVersion0(noted.TaggregateId, noted.Receipt)));
         }
      }
   }
}
