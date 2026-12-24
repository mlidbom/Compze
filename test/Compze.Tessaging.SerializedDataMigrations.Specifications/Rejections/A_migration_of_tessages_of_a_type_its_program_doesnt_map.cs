using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.Tessaging.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.SerializedDataMigrations.Specifications.Rejections;

///<summary>The clerk of the build of version 0 sends the archive a <see cref="FileReceiptAsOfVersion0"/>, which the archive admits and fails to<br/>
/// handle: it waits in the archive's inbox, and the clerk's outbox stores it as the last tessage the archive received. Both stop, and a<br/>
/// migration program whose type map doesn't map the tommand's type, as a build that no longer has it, migrates the database.</summary>
public class A_migration_of_tessages_of_a_type_its_program_doesnt_map : ApplicationDomainDatabase
{
   InvalidOperationException? _rejection;

   protected override async Task InitializeAsyncInternal()
   {
      using var registry = new TemporaryEndpointRegistry();
      var environment = new ApplicationEnvironment(registry.Registry);
      using var clock = new RunningFakeTimeProvider();
      var archive = new Archive(version: 0);
      await using(var archiveEndpoint = archive.Build(CreateContainerBuilder(0), environment))
      {
         await archiveEndpoint.StartAsync();
         await using var clerkEndpoint = new Clerk(clock).Build(CreateContainerBuilder(0), environment);
         await clerkEndpoint.StartAsync();
         await clerkEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FileReceiptAsOfVersion0(new Receipt(Guid.NewGuid(), accepted: true, refusalReason: null).AsOfVersion0()));
         await archive.AwaitFailedHandlingAttemptsAsync(typeof(FileReceiptAsOfVersion0));
      }

      _rejection = await GetRejectionAsync(() => CreateMigrator(ApplicationBuilds.CreateTypeMap(ApplicationBuilds.Version1, excludedTypes: typeof(FileReceipt))).MigrateAsync());
   }

   ///<summary>The name the database's type id interner last knew the tommand's type by: its full name and its assembly's.</summary>
   static string LastKnownTypeName => $"{typeof(FileReceiptAsOfVersion0).FullName}, {typeof(FileReceiptAsOfVersion0).Assembly.GetName().Name}";

   [PCT] public void the_rejection_names_the_type_by_the_name_the_database_last_knew_it_by_in_the_archives_inbox() =>
      _rejection!.Message.Must().Contain($"The inbox of the endpoint Archive: {LastKnownTypeName}.");

   [PCT] public void the_rejection_names_the_type_in_the_clerks_outbox_saying_that_its_delivered_tessages_may_be_deleted() =>
      _rejection!.Message.Must().Contain($"The outbox of the endpoint Clerk: {LastKnownTypeName}, every tessage of which there is delivered, so that they may be deleted instead.");
}
