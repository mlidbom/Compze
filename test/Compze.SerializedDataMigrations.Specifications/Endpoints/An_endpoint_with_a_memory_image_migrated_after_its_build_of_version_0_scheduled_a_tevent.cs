using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.SerializedData;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.Endpoints;

///<summary>The clerk of the build of version 0, an endpoint with a memory image, stores a receipt book in its memory image, and in its inbox a<br/>
/// tevent it schedules to publish a day later, both in one domain database. Every receipt has the members that version 1 renamed under<br/>
/// their names of version 0. The clerk stops, the migration program migrates the database, and the build of version 1 starts it two days<br/>
/// later.</summary>
public class An_endpoint_with_a_memory_image_migrated_after_its_build_of_version_0_scheduled_a_tevent : ApplicationDomainDatabase
{
   static readonly Receipt ScheduledReceipt = new(Guid.NewGuid(), accepted: false, refusalReason: "Unreadable");

   SerializedDataMigrationResult _migration = null!;
   IReadOnlyList<Receipt> _bookReceipts = null!;
   Receipt _filedReceipt = null!;

   protected override async Task InitializeAsyncInternal()
   {
      using var registry = new TemporaryEndpointRegistry();
      var environment = new ApplicationEnvironment(registry.Registry);

      using var version0Clock = new RunningFakeTimeProvider();
      await using(var version0Endpoint = new Clerk(version: 0, version0Clock).Build(CreateContainerBuilder(0), environment))
      {
         await version0Endpoint.StartAsync();
         await version0Endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
         {
            ReceiptBookAsOfVersion0.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), BookId, Receipts);
            await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAtAsync(new ReceiptFiledAsOfVersion0(ScheduledReceipt.AsOfVersion0()), version0Clock.GetUtcNow().AddDays(1));
         });
      }

      _migration = await CreateMigrator().MigrateAsync();

      using var version1Clock = new RunningFakeTimeProvider();
      version1Clock.Advance(TimeSpan.FromDays(2));
      var version1Clerk = new Clerk(version: 1, version1Clock);
      await using var version1Endpoint = version1Clerk.Build(CreateContainerBuilder(1), environment);
      await version1Endpoint.StartAsync();
      _filedReceipt = await version1Clerk.GetFiledReceiptAsync();
      _bookReceipts = version1Endpoint.ServiceLocator.Resolve<ITaggregateStoreReader>().Get<ReceiptBook>(BookId).Receipts;
   }

   [PCT] public void the_migration_was_from_version_0() => _migration.SourceVersions.GetVersion(typeof(Receipt).Assembly).Must().Be(0);

   [PCT] public void the_migration_was_to_version_1() => _migration.TargetVersions.GetVersion(typeof(Receipt).Assembly).Must().Be(ApplicationBuilds.Version1);

   [PCT] public void the_memory_image_has_the_receipts_its_book_stored() => _bookReceipts.Must().SequenceEqual(Receipts);

   [PCT] public void the_endpoint_handles_the_tevent_with_the_receipt_it_scheduled() => _filedReceipt.Must().Be(ScheduledReceipt);
}
