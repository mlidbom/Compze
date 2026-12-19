using Compze.Internals.Logging;
using Compze.Internals.Sql.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Internals.Sql.MySql.Wiring;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Layer = Compze.Teventive.MemoryImageStateStore.MySql._private.MySqlMemoryImageStateStoreSqlLayer;

namespace Compze.Teventive.MemoryImageStateStore.MySql.Wiring;

///<summary>Registers the SQL of a memory image state store kept in a MySQL domain database's tables.</summary>
public static class MySqlMemoryImageStateStoreRegistrar
{
   ///<summary>Registers, for a memory image state store composed with <see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>, the SQL of its<br/>
   /// tables in the MySQL domain database this container declares, with <c>MySqlDomainDatabase(...)</c>, and contributes the<br/>
   /// tables to the database's schema. The container then resolves <see cref="ITaggregateTables"/>, which holds the tables for a batch,<br/>
   /// with or without a store composed.</summary>
   public static IComponentRegistrar MySqlMemoryImageStateStoreSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.MySqlDatabaseProcessLocks()
                      .MySqlSchemaContribution(Layer.SchemaCreationSql)
                      .Register(Singleton.For<IMemoryImageStateStoreSqlLayer>()
                                         .CreatedBy((IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new Layer(connectionPool, schemaManager, processLocks)))
                      .TaggregateTablesOverTheSqlLayer();
   }
}
