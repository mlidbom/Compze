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
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.Endpoints;

///<summary>The build of version 0 of an application of two endpoints that share a domain database, the clerk and the archive, stores<br/>
/// something everywhere the database stores a consumer's types: the clerk's memory image stores a receipt book; the archive's inbox holds<br/>
/// a tommand and a tevent its build fails to handle; the clerk's outbox holds a tommand for the archive, which stopped; and the clerk's<br/>
/// inbox holds a tevent it scheduled to publish a day later. Every receipt has the members that version 1 renamed under their names of<br/>
/// version 0. Both endpoints stop, the migration program migrates the database, and the build of version 1 starts two days later.</summary>
public class An_application_migrated_after_its_build_of_version_0_stored_tessages_waiting_everywhere : AnApplicationsDomainDatabase
{
   static readonly Receipt WaitingInTheArchivesInboxAsATommand = new(Guid.NewGuid(), accepted: true, refusalReason: null);
   static readonly Receipt WaitingInTheArchivesInboxAsATevent = new(Guid.NewGuid(), accepted: false, refusalReason: "Unreadable");
   static readonly Receipt WaitingInTheClerksOutbox = new(Guid.NewGuid(), accepted: false, refusalReason: "Too late");
   static readonly Receipt ScheduledByTheClerk = new(Guid.NewGuid(), accepted: true, refusalReason: null);

   SerializedDataMigrationResult _migration = null!;
   IReadOnlyList<Receipt> _theClerksBook = null!;
   IReadOnlyList<Receipt> _filedByTheArchive = null!;

   protected override async Task InitializeAsyncInternal()
   {
      using var registry = new EndpointRegistryInATemporaryDirectory();
      var environment = new TheApplicationsEnvironment(registry.Registry);
      using var clockOfVersion0 = new RunningFakeTimeProvider();

      var archiveOfVersion0 = new Archive(version: 0);
      var archiving = archiveOfVersion0.Build(ABuilderOfTheBuild(0), environment);
      await archiving.StartAsync();
      var clerking = new Clerk(version: 0, clockOfVersion0).Build(ABuilderOfTheBuild(0), environment);
      await clerking.StartAsync();
      await clerking.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork =>
      {
         ReceiptBookAsOfVersion0.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), TheBooksId, TheReceipts);
         return Task.CompletedTask;
      });
      await clerking.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FileReceiptAsOfVersion0(WaitingInTheArchivesInboxAsATommand.AsOfVersion0()));
      await clerking.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new ReceiptFiledAsOfVersion0(WaitingInTheArchivesInboxAsATevent.AsOfVersion0()));
      await archiveOfVersion0.TriesThatFailedAsync(typeof(FileReceiptAsOfVersion0), typeof(ReceiptFiledAsOfVersion0));
      await archiving.DisposeAsync();

      await clerking.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FileReceiptAsOfVersion0(WaitingInTheClerksOutbox.AsOfVersion0()));
      await clerking.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>()
                                                                                   .PublishAtAsync(new ReceiptFiledAsOfVersion0(ScheduledByTheClerk.AsOfVersion0()), clockOfVersion0.GetUtcNow().AddDays(1)));
      await clerking.DisposeAsync();

      _migration = await TheMigrationProgramsMigrator().MigrateAsync();

      using var clockOfVersion1 = new RunningFakeTimeProvider();
      clockOfVersion1.Advance(TimeSpan.FromDays(2));
      var archiveOfVersion1 = new Archive(version: 1);
      await using var archivingAgain = archiveOfVersion1.Build(ABuilderOfTheBuild(1), environment);
      await archivingAgain.StartAsync();
      await using var clerkingAgain = new Clerk(version: 1, clockOfVersion1).Build(ABuilderOfTheBuild(1), environment);
      await clerkingAgain.StartAsync();
      _filedByTheArchive = [await archiveOfVersion1.NextFiledAsync(), await archiveOfVersion1.NextFiledAsync(), await archiveOfVersion1.NextFiledAsync(), await archiveOfVersion1.NextFiledAsync()];
      _theClerksBook = clerkingAgain.ServiceLocator.Resolve<ITaggregateStoreReader>().Get<ReceiptBook>(TheBooksId).Receipts;
   }

   [PCT] public void the_migration_was_from_version_0() => _migration.From.VersionOf(typeof(Receipt).Assembly).Must().Be(0);

   [PCT] public void the_migration_was_to_version_1() => _migration.To.VersionOf(typeof(Receipt).Assembly).Must().Be(TheBuilds.Version1);

   [PCT] public void the_clerks_memory_image_has_the_receipts_its_book_stored() => _theClerksBook.Must().SequenceEqual(TheReceipts);

   [PCT] public void the_archive_files_the_receipt_of_the_tommand_waiting_in_its_inbox() => _filedByTheArchive.Must().Contain(WaitingInTheArchivesInboxAsATommand);

   [PCT] public void the_archive_files_the_receipt_of_the_tevent_waiting_in_its_inbox() => _filedByTheArchive.Must().Contain(WaitingInTheArchivesInboxAsATevent);

   [PCT] public void the_archive_files_the_receipt_of_the_tommand_waiting_in_the_clerks_outbox() => _filedByTheArchive.Must().Contain(WaitingInTheClerksOutbox);

   [PCT] public void the_archive_files_the_receipt_of_the_tevent_the_clerk_scheduled() => _filedByTheArchive.Must().Contain(ScheduledByTheClerk);
}
