using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MySql.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Teventive.MemoryImageStateStore.MicrosoftSql.Wiring;
using Compze.Teventive.MemoryImageStateStore.MySql.Wiring;
using Compze.Teventive.MemoryImageStateStore.PostgreSql.Wiring;
using Compze.Internals.Testing;
using System.Diagnostics;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>Declares a domain database of the current test's persistence layer, and the memory image state store's tables in it, the way a<br/>
/// consumer declares them: the database's public registrar extension, then the store's SQL layer for it.</summary>
static class MemoryImageStateStoreInTablesTestingRegistrar
{
   internal static IComponentRegistrar CurrentTestsDomainDatabaseWithTheMemoryImageStateStoresSqlLayer(this IComponentRegistrar registrar, string connectionStringName)
   {
      registrar.CurrentTestsDbPoolIfNotCloneContainer();
      return TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => registrar.MsSqlDomainDatabase(connectionStringName).MsSqlMemoryImageStateStoreSqlLayer(),
         SqlLayer.MySql => registrar.MySqlDomainDatabase(connectionStringName).MySqlMemoryImageStateStoreSqlLayer(),
         SqlLayer.PgSql => registrar.PgSqlDomainDatabase(connectionStringName).PgSqlMemoryImageStateStoreSqlLayer(),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
   }
}
