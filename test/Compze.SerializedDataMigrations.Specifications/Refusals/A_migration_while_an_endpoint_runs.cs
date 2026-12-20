using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.Refusals;

///<summary>The clerk of the build of version 0 stores a receipt book in its memory image, and runs on while the migration program migrates<br/>
/// the database.</summary>
public class A_migration_while_an_endpoint_runs : AnApplicationsDomainDatabase
{
   InvalidOperationException? _refusal;
   string _snapshotAfterwards = null!;

   protected override async Task InitializeAsyncInternal()
   {
      using var registry = new EndpointRegistryInATemporaryDirectory();
      using var clock = new RunningFakeTimeProvider();
      await using var clerking = new Clerk(version: 0, clock).Build(ABuilderOfTheBuild(0), new TheApplicationsEnvironment(registry.Registry));
      await clerking.StartAsync();
      await clerking.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork =>
      {
         ReceiptBookAsOfVersion0.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), TheBooksId, TheReceipts);
         return Task.CompletedTask;
      });
      _refusal = await RefusalOfAsync(() => TheMigrationProgramsMigrator().MigrateAsync());
      _snapshotAfterwards = TheStoredSnapshot();
   }

   [PCT] public void the_refusal_says_the_endpoint_runs() => _refusal!.Message.Must().Contain("The endpoint Clerk runs");

   [PCT] public void the_memory_image_is_not_migrated() => _snapshotAfterwards.Must().Contain("\"WhyRefused\"");
}
