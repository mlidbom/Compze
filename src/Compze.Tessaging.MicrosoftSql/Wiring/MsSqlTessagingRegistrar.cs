using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.Common.TestPools;
using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Compze.Internals.Sql.MicrosoftSql.Wiring;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.MicrosoftSql._private;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql.Wiring;

namespace Compze.Tessaging.MicrosoftSql.Wiring;

///<summary>Registers the SQL Server backend for Tessaging.</summary>
public static class MsSqlTessagingRegistrar
{
   ///<summary>Contributes the inbox, outbox, peer registry and endpoint catalog tables to the domain database's schema, and migrates the<br/>
   /// inboxes and outboxes of its endpoints in a migration of the database's serialized data.<br/>
   /// Declare the database first with <c>MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar MsSqlTessagingSqlLayer(this IComponentRegistrar registrar) =>
      registrar.MsSqlTypeIdInterner()
               .MsSqlDatabaseProcessLocks()
               .RegisterEndpointTableNumbering((PooledDomainDatabase database, EndpointId endpoint) => database.GetOrAssignEndpointNumber(endpoint.Value))
               .CreateSchemaManagerOnEndpointBuild<MsSqlSqlLayerSchemaManager>()
               .RegisterHostedEndpointTables(endpoint => endpoint.MsSqlSchemaContribution((EndpointTableSet tables) => MsSqlInboxSqlLayer.SchemaCreationSql(tables))
                                                                            .MsSqlSchemaContribution((EndpointTableSet tables) => MsSqlOutboxSqlLayer.SchemaCreationSql(tables))
                                                                            .MsSqlSchemaContribution((EndpointTableSet tables) => MsSqlPeerRegistrySqlLayer.SchemaCreationSql(tables)))
               .MsSqlSchemaContribution(MsSqlEndpointCatalogSqlLayer.SchemaCreationSql)
               .Register(
         Singleton.ForSet<ITessagingSqlLayer.IDomainDatabaseFailures>().CreatedBy(() => new MsSqlDomainDatabaseFailures()),
         Singleton.For<ITessagingSqlLayer.IEndpointCatalogSqlLayer>()
                  .CreatedBy((IMsSqlConnectionPool endpointSqlConnection, MsSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new MsSqlEndpointCatalogSqlLayer(endpointSqlConnection, schemaManager, processLocks)),
         //sqlcmd connects with QUOTED_IDENTIFIER off, and then SQL Server rejects a deletion from a table with a filtered index.
         Singleton.For<DeletionSqlDialect>().Instance(new DeletionSqlDialect(falseLiteral: "0", sessionSettings: ["SET QUOTED_IDENTIFIER ON;"])),
         Singleton.For<StoredTypes>()
                  .CreatedBy((ITypeIdInterner interner, ITypeIdInternerPersistence interned) => new StoredTypes(interner.TryGetTypeId, interner.FindLastKnownName, interner.GetOrInternId, interned.FindIdBySpelling)),
         Singleton.For<ITessagingSqlLayer.IOutboxSqlLayer>()
                  .CreatedBy((IMsSqlConnectionPool endpointSqlConnection, MsSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, StoredTypes storedTypes, DeletionSqlDialect dialect, EndpointTableSet tables) => new MsSqlOutboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, storedTypes, dialect, tables)),
         Singleton.For<ITessagingSqlLayer.IInboxSqlLayer>()
                  .CreatedBy((IMsSqlConnectionPool endpointSqlConnection, MsSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, StoredTypes storedTypes, EndpointTableSet tables) => new MsSqlInboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, storedTypes, tables)),
         Singleton.For<ITessagingSqlLayer.IPeerRegistrySqlLayer>()
                  .CreatedBy((IMsSqlConnectionPool endpointSqlConnection, MsSqlSqlLayerSchemaManager schemaManager, EndpointTableSet tables) => new MsSqlPeerRegistrySqlLayer(endpointSqlConnection, schemaManager, tables)))
               .EndpointTessagesMigration((ITypeIdInterner interner, int internedId) => interner.TryGetTypeId(internedId, out var typeId) ? typeId : null)
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy((EndpointTessagesMigration endpoints) => new MsSqlEndpointTessagesMigrator(endpoints)));
}
