using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.Common.TestPools;
using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;
using Compze.Internals.Sql.PostgreSql.Wiring;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.PostgreSql._private;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.PostgreSql.Wiring;

namespace Compze.Tessaging.PostgreSql.Wiring;

///<summary>Registers the PostgreSQL backend for Tessaging.</summary>
public static class PgSqlTessagingRegistrar
{
   ///<summary>Contributes the inbox, outbox, peer registry and endpoint catalog tables to the domain database's schema, and migrates the<br/>
   /// inboxes and outboxes of its endpoints in a migration of the database's serialized data.<br/>
   /// Declare the database first with <c>PgSqlDomainDatabaseRegistrar.PgSqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar PgSqlTessagingSqlLayer(this IComponentRegistrar registrar) =>
      registrar.PgSqlTypeIdInterner()
               .PgSqlDatabaseProcessLocks()
               .RegisterEndpointTableNumbering((PooledDomainDatabase database, EndpointId endpoint) => database.GetOrAssignEndpointNumber(endpoint.Value))
               .CreateSchemaManagerOnEndpointBuild<PgSqlSqlLayerSchemaManager>()
               .RegisterHostedEndpointTables(endpoint => endpoint.PgSqlSchemaContribution((EndpointTableSet tables) => PgSqlInboxSqlLayer.SchemaCreationStatements(tables))
                                                                            .PgSqlSchemaContribution((EndpointTableSet tables) => PgSqlOutboxSqlLayer.SchemaCreationStatements(tables))
                                                                            .PgSqlSchemaContribution((EndpointTableSet tables) => PgSqlPeerRegistrySqlLayer.SchemaCreationStatements(tables)))
               .PgSqlSchemaContribution(PgSqlEndpointCatalogSqlLayer.SchemaCreationStatements)
               .Register(
         Singleton.ForSet<ITessagingSqlLayer.IDomainDatabaseFailures>().CreatedBy(() => new PgSqlDomainDatabaseFailures()),
         Singleton.For<ITessagingSqlLayer.IEndpointCatalogSqlLayer>()
                  .CreatedBy((IPgSqlConnectionPool endpointSqlConnection, PgSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new PgSqlEndpointCatalogSqlLayer(endpointSqlConnection, schemaManager, processLocks)),
         Singleton.For<DeletionSqlDialect>().Instance(new DeletionSqlDialect(falseLiteral: "false", sessionSettings: [])),
         Singleton.For<StoredTypes>()
                  .CreatedBy((ITypeIdInterner interner, ITypeIdInternerPersistence interned) => new StoredTypes(interner.TryGetTypeId, interner.FindLastKnownName, interner.GetOrInternId, interned.FindIdBySpelling)),
         Singleton.For<ITessagingSqlLayer.IOutboxSqlLayer>()
                  .CreatedBy((IPgSqlConnectionPool endpointSqlConnection, PgSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, StoredTypes storedTypes, DeletionSqlDialect dialect, EndpointTableSet tables) => new PgSqlOutboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, storedTypes, dialect, tables)),
         Singleton.For<ITessagingSqlLayer.IInboxSqlLayer>()
                  .CreatedBy((IPgSqlConnectionPool endpointSqlConnection, PgSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, StoredTypes storedTypes, EndpointTableSet tables) => new PgSqlInboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, storedTypes, tables)),
         Singleton.For<ITessagingSqlLayer.IPeerRegistrySqlLayer>()
                  .CreatedBy((IPgSqlConnectionPool endpointSqlConnection, PgSqlSqlLayerSchemaManager schemaManager, EndpointTableSet tables) => new PgSqlPeerRegistrySqlLayer(endpointSqlConnection, schemaManager, tables)))
               .EndpointTessagesMigration((ITypeIdInterner interner, int internedId) => interner.TryGetTypeId(internedId, out var typeId) ? typeId : null)
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy((EndpointTessagesMigration endpoints) => new PgSqlEndpointTessagesMigrator(endpoints)));
}
