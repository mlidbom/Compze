using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Compze.Internals.Sql.MicrosoftSql.Wiring;
using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore.MicrosoftSql._private;
using Layer = Compze.Teventive.MemoryImageStateStore.MicrosoftSql._private.MsSqlMemoryImageStateStoreSqlLayer;

namespace Compze.Teventive.MemoryImageStateStore.MicrosoftSql.Wiring;

///<summary>Registers the SQL of a memory image state store with its storage in a SQL Server domain database's tables.</summary>
public static class MsSqlMemoryImageStateStoreRegistrar
{
   ///<summary>Registers, for a memory image state store composed with <see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>, the SQL of its<br/>
   /// tables in the SQL Server domain database this container declares, with <c>MsSqlDomainDatabase(...)</c>, and contributes the<br/>
   /// tables to the database's schema. The container then resolves <see cref="ITaggregateTables"/>, which holds the tables for a batch,<br/>
   /// with or without a store composed, and migrates the rows in a migration of the database's serialized data.</summary>
   public static IComponentRegistrar MsSqlMemoryImageStateStoreSqlLayer(this IComponentRegistrar registrar) =>
      registrar.MsSqlDatabaseProcessLocks()
               .MsSqlSchemaContribution(Layer.SchemaCreationSql)
               .Register(Singleton.For<IMemoryImageStateStoreSqlLayer>()
                                  .CreatedBy((IMsSqlConnectionPool connectionPool, MsSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new Layer(connectionPool, schemaManager, processLocks)))
               .TaggregateTablesOverTheSqlLayer()
               .TaggregateTablesMigrationOverTheSqlLayer()
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>()
                                             .CreatedBy((TaggregateTablesMigration tables) => new MsSqlMemoryImageStateStoreMigrator(tables)));
}
