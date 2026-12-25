using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.SerializedData;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.Teventive.MemoryImageStateStore.PostgreSql.Wiring;
using Compze.Teventive.TeventStore.PostgreSql.Wiring;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.Documentation.SerializedData.SerializedDataVersions;

#pragma warning disable // Documentation example code: an application's migration program.
// ReSharper disable UnusedType.Global
// ReSharper disable UnusedMember.Global

// ReSharper disable once CheckNamespace
namespace Compze.Documentation.SerializedData.MigratingADomainDatabase;

#region migration-program
static class MigrationProgram
{
   internal static async Task RunAsync(string connectionString)
   {
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      containerBuilder.Registrar
                      .PgSqlDomainDatabase("Orders", connectionString)
                      .PgSqlTessagingSqlLayer()
                      .PgSqlMemoryImageStateStoreSqlLayer()
                      .PgSqlTeventStoreSqlLayer()
                      .RequireMappedTypesFromAssemblyContaining<Receipt>();
      await using var container = containerBuilder.Build();

      var migration = await container.RootResolver.Resolve<ISerializedDataMigrator>().MigrateAsync();
      Console.WriteLine($"Rewrote {migration.RewrittenValueCount} values, from {migration.SourceVersions} to {migration.TargetVersions}.");
   }
}
#endregion
