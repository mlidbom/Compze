using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.Common.TestPools;
using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Internals.Sql.MySql.Wiring;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.MySql._private;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.MySql.Wiring;

namespace Compze.Tessaging.MySql.Wiring;

///<summary>Registers the MySQL backend for Tessaging.</summary>
public static class MySqlTessagingRegistrar
{
   ///<summary>Contributes the inbox, outbox, peer registry and endpoint catalog tables to the domain database's schema, and migrates the<br/>
   /// inboxes and outboxes of its endpoints in a migration of the database's serialized data.<br/>
   /// Declare the database first with <c>MySqlDomainDatabaseRegistrar.MySqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar MySqlTessagingSqlLayer(this IComponentRegistrar registrar) =>
      registrar.MySqlTypeIdInterner()
               .MySqlDatabaseProcessLocks()
               .RegisterEndpointTableNumbering((PooledDomainDatabase database, EndpointId endpoint) => database.GetOrAssignEndpointNumber(endpoint.Value))
               .CreateSchemaManagerOnEndpointBuild<MySqlSqlLayerSchemaManager>()
               .RegisterHostedEndpointTables(endpoint => endpoint.MySqlSchemaContribution((EndpointTableSet tables) => MySqlInboxSqlLayer.SchemaCreationSql(tables))
                                                                            .MySqlSchemaContribution((EndpointTableSet tables) => MySqlOutboxSqlLayer.SchemaCreationSql(tables))
                                                                            .MySqlSchemaContribution((EndpointTableSet tables) => MySqlPeerRegistrySqlLayer.SchemaCreationSql(tables)))
               .MySqlSchemaContribution(MySqlEndpointCatalogSqlLayer.SchemaCreationSql)
               .Register(
         Singleton.ForSet<ITessagingSqlLayer.IDomainDatabaseFailures>().CreatedBy(() => new MySqlDomainDatabaseFailures()),
         Singleton.For<ITessagingSqlLayer.IEndpointCatalogSqlLayer>()
                  .CreatedBy((IMySqlConnectionPool endpointSqlConnection, MySqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new MySqlEndpointCatalogSqlLayer(endpointSqlConnection, schemaManager, processLocks)),
         //MySQL Workbench connects with safe updates on, which reject a deletion that no key limits.
         Singleton.For<DeletionSqlDialect>().Instance(new DeletionSqlDialect(falseLiteral: "0", sessionSettings: ["SET SQL_SAFE_UPDATES = 0;"])),
         Singleton.For<StoredTypes>()
                  .CreatedBy((ITypeIdInterner interner, ITypeIdInternerPersistence interned) => new StoredTypes(interner.TryGetTypeId, interner.FindLastKnownName, interner.GetOrInternId, interned.FindIdBySpelling)),
         Singleton.For<ITessagingSqlLayer.IOutboxSqlLayer>()
                  .CreatedBy((IMySqlConnectionPool endpointSqlConnection, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, StoredTypes storedTypes, DeletionSqlDialect dialect, EndpointTableSet tables) => new MySqlOutboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, storedTypes, dialect, tables)),
         Singleton.For<ITessagingSqlLayer.IInboxSqlLayer>()
                  .CreatedBy((IMySqlConnectionPool endpointSqlConnection, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, StoredTypes storedTypes, EndpointTableSet tables) => new MySqlInboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, storedTypes, tables)),
         Singleton.For<ITessagingSqlLayer.IPeerRegistrySqlLayer>()
                  .CreatedBy((IMySqlConnectionPool endpointSqlConnection, MySqlSqlLayerSchemaManager schemaManager, EndpointTableSet tables) => new MySqlPeerRegistrySqlLayer(endpointSqlConnection, schemaManager, tables)))
               .EndpointTessagesMigration((ITypeIdInterner interner, int internedId) => interner.TryGetTypeId(internedId, out var typeId) ? typeId : null)
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy((EndpointTessagesMigration endpoints) => new MySqlEndpointTessagesMigrator(endpoints)));
}
