using Compze.DependencyInjection;
using Compze.Must;
using Compze.SerializedDataMigrations.Specifications.TestInfrastructure;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.SerializedDataMigrations.Specifications.Refusals;

///<summary>The clerk of the build of version 0 sends the archive a <see cref="FileReceiptAsOfVersion0"/>, which the archive admits and fails to<br/>
/// handle: it waits in the archive's inbox, and the clerk's outbox stores it as the last tessage the archive received. Both stop, and a<br/>
/// migration program whose type map doesn't map the tommand's type, as a build that no longer has it, migrates the database.</summary>
public class A_migration_of_tessages_of_a_type_its_program_doesnt_map : AnApplicationsDomainDatabase
{
   InvalidOperationException? _refusal;

   protected override async Task InitializeAsyncInternal()
   {
      using var registry = new EndpointRegistryInATemporaryDirectory();
      var environment = new TheApplicationsEnvironment(registry.Registry);
      using var clock = new RunningFakeTimeProvider();
      var archive = new Archive(version: 0);
      await using(var archiving = archive.Build(ABuilderOfTheBuild(0), environment))
      {
         await archiving.StartAsync();
         await using var clerking = new Clerk(version: 0, clock).Build(ABuilderOfTheBuild(0), environment);
         await clerking.StartAsync();
         await clerking.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FileReceiptAsOfVersion0(TheReceipts[0].AsOfVersion0()));
         await archive.TriesThatFailedAsync(typeof(FileReceiptAsOfVersion0));
      }

      _refusal = await RefusalOfAsync(() => TheMigrationProgramsMigrator(TheBuilds.TypeMapOf(TheBuilds.Version1, leftUnmapped: typeof(FileReceipt))).MigrateAsync());
   }

   ///<summary>The name the database's type id interner last knew the tommand's type by: its full name and its assembly's.</summary>
   static string TheNameTheDatabaseLastKnewTheTypeBy => $"{typeof(FileReceiptAsOfVersion0).FullName}, {typeof(FileReceiptAsOfVersion0).Assembly.GetName().Name}";

   [PCT] public void the_refusal_names_the_type_by_the_name_the_database_last_knew_it_by_in_the_archives_inbox() =>
      _refusal!.Message.Must().Contain($"The inbox of the endpoint Archive: {TheNameTheDatabaseLastKnewTheTypeBy}.");

   [PCT] public void the_refusal_names_the_type_in_the_clerks_outbox_saying_that_its_delivered_tessages_may_be_deleted() =>
      _refusal!.Message.Must().Contain($"The outbox of the endpoint Clerk: {TheNameTheDatabaseLastKnewTheTypeBy}, every tessage of which there is delivered, so that they may be deleted instead.");
}
