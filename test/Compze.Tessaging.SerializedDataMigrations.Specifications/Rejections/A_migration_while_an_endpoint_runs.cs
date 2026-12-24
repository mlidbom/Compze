using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.Tessaging.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.SerializedDataMigrations.Specifications.Rejections;

///<summary>The clerk of the build of version 0 sends the archive a <see cref="FileReceiptAsOfVersion0"/>, which waits in the archive's inbox as<br/>
/// the archive fails to handle it. The archive runs on while the migration program migrates the database, then stops, and the build of<br/>
/// version 0 starts it again.</summary>
public class A_migration_while_an_endpoint_runs : ApplicationDomainDatabase
{
   static readonly Receipt QueuedReceipt = new(Guid.NewGuid(), accepted: false, refusalReason: "Too late");

   InvalidOperationException? _rejection;
   object _tessageTheRestartedArchiveReads = null!;

   protected override async Task InitializeAsyncInternal()
   {
      using var registry = new TemporaryEndpointRegistry();
      var environment = new ApplicationEnvironment(registry.Registry);
      using var clock = new RunningFakeTimeProvider();
      var archive = new Archive(version: 0);
      await using(var archiveEndpoint = archive.Build(CreateContainerBuilder(0), environment))
      {
         await archiveEndpoint.StartAsync();
         await using(var clerkEndpoint = new Clerk(clock).Build(CreateContainerBuilder(0), environment))
         {
            await clerkEndpoint.StartAsync();
            await clerkEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FileReceiptAsOfVersion0(QueuedReceipt.AsOfVersion0()));
            await archive.AwaitFailedHandlingAttemptsAsync(typeof(FileReceiptAsOfVersion0));
         }

         _rejection = await GetRejectionAsync(() => CreateMigrator().MigrateAsync());
      }

      var restartedArchive = new Archive(version: 0);
      await using var restartedArchiveEndpoint = restartedArchive.Build(CreateContainerBuilder(0), environment);
      await restartedArchiveEndpoint.StartAsync();
      _tessageTheRestartedArchiveReads = await restartedArchive.ReadNextFailedTessageAsync();
   }

   [PCT] public void the_rejection_says_the_endpoint_runs() => _rejection!.Message.Must().Contain("The endpoint Archive runs");

   [PCT] public void the_build_of_version_0_still_reads_the_tommand_queued_in_the_inbox() =>
      ((FileReceiptAsOfVersion0)_tessageTheRestartedArchiveReads).Receipt.AsOfVersion1().Must().Be(QueuedReceipt);
}
