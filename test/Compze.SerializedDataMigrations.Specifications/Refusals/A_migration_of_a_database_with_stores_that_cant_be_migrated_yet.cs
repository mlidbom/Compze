using Compze.Must;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.Refusals;

///<summary>A memory image of the build of version 0 stores a receipt book, and the migration program, which also declares a store whose<br/>
/// serialized data can't be migrated yet, migrates the database.</summary>
public abstract class A_migration_of_a_database_with_stores_that_cant_be_migrated_yet : AnApplicationsDomainDatabase
{
   protected InvalidOperationException? Refusal { get; private set; }
   string _snapshotAfterwards = null!;

   protected override async Task InitializeAsyncInternal()
   {
      var memoryImage = AMemoryImageOfTheBuild(0);
      StoreTheBookIn(memoryImage, version: 0);
      await EndAsync(memoryImage);
      Refusal = await RefusalOfAsync(() => TheMigrationProgramsMigrator(alsoDeclaring: DeclareTheStore).MigrateAsync());
      _snapshotAfterwards = TheStoredSnapshot();
   }

   ///<summary>Declares the store that can't be migrated yet in the program's container.</summary>
   private protected abstract void DeclareTheStore(Compze.DependencyInjection.Abstractions.IComponentRegistrar registrar);

   ///<summary>Whether the memory image is stored as it was, after the refusal.</summary>
   protected bool TheMemoryImageIsNotMigrated => _snapshotAfterwards.Contains("\"WhyRefused\"", StringComparison.Ordinal);

   public class whose_program_declares_the_tevent_store : A_migration_of_a_database_with_stores_that_cant_be_migrated_yet
   {
      private protected override void DeclareTheStore(Compze.DependencyInjection.Abstractions.IComponentRegistrar registrar) => registrar.TheTeventStoresSqlLayer();

      [PCT] public void the_refusal_says_the_tevent_stores_data_cant_be_migrated_yet() => Refusal!.Message.Must().Contain("The tevent store's serialized data can't be migrated yet");

      [PCT] public void the_memory_image_is_not_migrated() => TheMemoryImageIsNotMigrated.Must().BeTrue();
   }

   public class whose_program_declares_the_document_db : A_migration_of_a_database_with_stores_that_cant_be_migrated_yet
   {
      private protected override void DeclareTheStore(Compze.DependencyInjection.Abstractions.IComponentRegistrar registrar) => registrar.TheDocumentDbsSqlLayer();

      [PCT] public void the_refusal_says_the_document_dbs_data_cant_be_migrated_yet() => Refusal!.Message.Must().Contain("The document db's serialized data can't be migrated yet");

      [PCT] public void the_memory_image_is_not_migrated() => TheMemoryImageIsNotMigrated.Must().BeTrue();
   }
}
