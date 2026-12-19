using Compze.Internals.Logging;
using Compze.Sql.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.Common.ProcessLocks;
using Compze.Sql.MicrosoftSql.Connections;
using Compze.Sql.MicrosoftSql.Schema;
using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Layer = Compze.Teventive.MemoryImageStateStore.MicrosoftSql._private.MsSqlMemoryImageStateStoreSqlLayer;

namespace Compze.Teventive.MemoryImageStateStore.MicrosoftSql.Wiring;

///<summary>Registers the SQL of a memory image state store kept in a SQL Server domain database's tables.</summary>
public static class MsSqlMemoryImageStateStoreRegistrar
{
   ///<summary>Registers, for a memory image state store composed with <see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>, the SQL of its<br/>
   /// tables in the SQL Server domain database this container declares, with <c>MsSqlDomainDatabase(...)</c>, and contributes the<br/>
   /// tables to the database's schema. The container then resolves <see cref="ITaggregateTables"/>, which holds the tables for a batch,<br/>
   /// with or without a store composed.</summary>
   public static IComponentRegistrar MsSqlMemoryImageStateStoreSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.MsSqlDatabaseProcessLocks()
                      .MsSqlSchemaContribution(Layer.SchemaCreationSql)
                      .Register(Singleton.For<IMemoryImageStateStoreSqlLayer>()
                                         .CreatedBy((IMsSqlConnectionPool connectionPool, MsSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new Layer(connectionPool, schemaManager, processLocks)))
                      .TaggregateTablesOverTheSqlLayer();
   }
}
