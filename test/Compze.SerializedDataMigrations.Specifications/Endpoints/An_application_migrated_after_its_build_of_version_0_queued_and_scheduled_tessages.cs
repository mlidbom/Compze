using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.SerializedData;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.Endpoints;

///<summary>The build of version 0 of an application of two endpoints that share a domain database, the clerk and the archive, stores<br/>
/// something everywhere the database stores a consumer's types: the clerk's memory image stores a receipt book; the archive's inbox holds<br/>
/// a tommand and a tevent its build fails to handle; the clerk's outbox holds a tommand for the archive, which stopped; and the clerk's<br/>
/// inbox holds a tevent it scheduled to publish a day later. Every receipt has the members that version 1 renamed under their names of<br/>
/// version 0. Both endpoints stop, the migration program migrates the database, and the build of version 1 starts two days later.</summary>
public class An_application_migrated_after_its_build_of_version_0_queued_and_scheduled_tessages : ApplicationDomainDatabase
{
   static readonly Receipt ArchiveInboxTommandReceipt = new(Guid.NewGuid(), accepted: true, refusalReason: null);
   static readonly Receipt ArchiveInboxTeventReceipt = new(Guid.NewGuid(), accepted: false, refusalReason: "Unreadable");
   static readonly Receipt ClerkOutboxReceipt = new(Guid.NewGuid(), accepted: false, refusalReason: "Too late");
   static readonly Receipt ScheduledReceipt = new(Guid.NewGuid(), accepted: true, refusalReason: null);

   SerializedDataMigrationResult _migration = null!;
   IReadOnlyList<Receipt> _clerkReceipts = null!;
   IReadOnlyList<Receipt> _archivedReceipts = null!;

   protected override async Task InitializeAsyncInternal()
   {
      using var registry = new TemporaryEndpointRegistry();
      var environment = new ApplicationEnvironment(registry.Registry);
      using var version0Clock = new RunningFakeTimeProvider();

      var version0Archive = new Archive(version: 0);
      var version0ArchiveEndpoint = version0Archive.Build(CreateContainerBuilder(0), environment);
      await version0ArchiveEndpoint.StartAsync();
      var version0ClerkEndpoint = new Clerk(version: 0, version0Clock).Build(CreateContainerBuilder(0), environment);
      await version0ClerkEndpoint.StartAsync();
      await version0ClerkEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork =>
      {
         ReceiptBookAsOfVersion0.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), BookId, Receipts);
         return Task.CompletedTask;
      });
      await version0ClerkEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FileReceiptAsOfVersion0(ArchiveInboxTommandReceipt.AsOfVersion0()));
      await version0ClerkEndpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new ReceiptFiledAsOfVersion0(ArchiveInboxTeventReceipt.AsOfVersion0()));
      await version0Archive.AwaitFailedHandlingAttemptsAsync(typeof(FileReceiptAsOfVersion0), typeof(ReceiptFiledAsOfVersion0));
      await version0ArchiveEndpoint.DisposeAsync();

      await version0ClerkEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FileReceiptAsOfVersion0(ClerkOutboxReceipt.AsOfVersion0()));
      await version0ClerkEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>()
                                                                                   .PublishAtAsync(new ReceiptFiledAsOfVersion0(ScheduledReceipt.AsOfVersion0()), version0Clock.GetUtcNow().AddDays(1)));
      await version0ClerkEndpoint.DisposeAsync();

      _migration = await CreateMigrator().MigrateAsync();

      using var version1Clock = new RunningFakeTimeProvider();
      version1Clock.Advance(TimeSpan.FromDays(2));
      var version1Archive = new Archive(version: 1);
      await using var version1ArchiveEndpoint = version1Archive.Build(CreateContainerBuilder(1), environment);
      await version1ArchiveEndpoint.StartAsync();
      await using var version1ClerkEndpoint = new Clerk(version: 1, version1Clock).Build(CreateContainerBuilder(1), environment);
      await version1ClerkEndpoint.StartAsync();
      _archivedReceipts = [await version1Archive.ReadNextFiledReceiptAsync(), await version1Archive.ReadNextFiledReceiptAsync(), await version1Archive.ReadNextFiledReceiptAsync(), await version1Archive.ReadNextFiledReceiptAsync()];
      _clerkReceipts = version1ClerkEndpoint.ServiceLocator.Resolve<ITaggregateStoreReader>().Get<ReceiptBook>(BookId).Receipts;
   }

   [PCT] public void the_migration_was_from_version_0() => _migration.SourceVersions.GetVersion(typeof(Receipt).Assembly).Must().Be(0);

   [PCT] public void the_migration_was_to_version_1() => _migration.TargetVersions.GetVersion(typeof(Receipt).Assembly).Must().Be(ApplicationBuilds.Version1);

   [PCT] public void the_clerks_memory_image_has_the_receipts_its_book_stored() => _clerkReceipts.Must().SequenceEqual(Receipts);

   [PCT] public void the_archive_files_the_receipt_of_the_tommand_queued_in_its_inbox() => _archivedReceipts.Must().Contain(ArchiveInboxTommandReceipt);

   [PCT] public void the_archive_files_the_receipt_of_the_tevent_queued_in_its_inbox() => _archivedReceipts.Must().Contain(ArchiveInboxTeventReceipt);

   [PCT] public void the_archive_files_the_receipt_of_the_tommand_queued_in_the_clerks_outbox() => _archivedReceipts.Must().Contain(ClerkOutboxReceipt);

   [PCT] public void the_archive_files_the_receipt_of_the_tevent_the_clerk_scheduled() => _archivedReceipts.Must().Contain(ScheduledReceipt);
}
