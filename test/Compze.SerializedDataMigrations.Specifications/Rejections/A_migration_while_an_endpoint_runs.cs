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

namespace Compze.SerializedDataMigrations.Specifications.Rejections;

///<summary>The clerk of the build of version 0 stores a receipt book in its memory image, and runs on while the migration program migrates<br/>
/// the database.</summary>
public class A_migration_while_an_endpoint_runs : ApplicationDomainDatabase
{
   InvalidOperationException? _rejection;
   string _snapshotAfterRejection = null!;

   protected override async Task InitializeAsyncInternal()
   {
      using var registry = new EndpointRegistryInATemporaryDirectory();
      using var clock = new RunningFakeTimeProvider();
      await using var clerkEndpoint = new Clerk(version: 0, clock).Build(CreateContainerBuilder(0), new ApplicationEnvironment(registry.Registry));
      await clerkEndpoint.StartAsync();
      await clerkEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork =>
      {
         ReceiptBookAsOfVersion0.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), BookId, Receipts);
         return Task.CompletedTask;
      });
      _rejection = await GetRejectionAsync(() => CreateMigrator().MigrateAsync());
      _snapshotAfterRejection = GetStoredSnapshot();
   }

   [PCT] public void the_rejection_says_the_endpoint_runs() => _rejection!.Message.Must().Contain("The endpoint Clerk runs");

   [PCT] public void the_memory_image_is_not_migrated() => _snapshotAfterRejection.Must().Contain("\"WhyRefused\"");
}
