using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.SerializedData;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.Teventive.MemoryImageStateStore.PostgreSql.Wiring;
using Compze.TypeIdentifiers.DependencyInjection;

namespace AnApplication;

///<summary>The program an application runs to migrate its domain database, after deploying a build that declares later serialized data<br/>
/// versions and before starting it, or at any later time when nothing else uses the database.</summary>
///<remarks>Its container declares what an endpoint's container declares of the database, and the type mappings of every assembly whose<br/>
/// types are stored in it: here an endpoint's inbox and outbox and a memory image state store, with types of one assembly.</remarks>
static class MigrationProgram
{
   internal static async Task RunAsync(string connectionString)
   {
      IContainerBuilder containerBuilder = new MicrosoftContainerBuilder();
      containerBuilder.Registrar
                      .PgSqlDomainDatabase("Orders", connectionString)
                      .PgSqlTessagingSqlLayer()
                      .PgSqlMemoryImageStateStoreSqlLayer()
                      .RequireMappedTypesFromAssemblyContaining<ReceiptSnapshot>();
      await using var container = containerBuilder.Build();

      var result = await container.RootResolver.Resolve<ISerializedDataMigrator>().MigrateAsync();
      Console.WriteLine($"Rewrote {result.RewrittenValueCount} values, from {result.From} to {result.To}.");
   }
}
