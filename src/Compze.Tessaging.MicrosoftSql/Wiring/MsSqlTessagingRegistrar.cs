using Compze.Internals.Logging;
using Compze.Sql.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Endpoints;
using Compze.TypeIdentifiers.Interning;
using Compze.Sql.MicrosoftSql.Wiring._internal;
using Compze.Tessaging.MicrosoftSql._private;

namespace Compze.Tessaging.MicrosoftSql.Wiring;

public static class MsSqlTessagingRegistrar
{
   public static IComponentRegistrar MsSqlTessagingSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.MsSqlTypeIdInternerOnTheDomainDatabase()
                      .MsSqlDatabaseProcessLocks()
                      .NumberEndpointTablesWhenPooled((PooledDomainDatabase database, EndpointId endpoint) => database.NumberOfAnEndpointJoining(endpoint.Value))
                      .CreateTheSchemaManagerAsTheEndpointIsBuilt<MsSqlSqlLayerSchemaManager>()
                      .MsSqlSchemaContribution((EndpointTableSet tables) => MsSqlInboxSqlLayer.SchemaCreationSql(tables))
                      .MsSqlSchemaContribution((EndpointTableSet tables) => MsSqlOutboxSqlLayer.SchemaCreationSql(tables))
                      .MsSqlSchemaContribution((EndpointTableSet tables) => MsSqlPeerRegistrySqlLayer.SchemaCreationSql(tables))
                      .MsSqlSchemaContribution(MsSqlEndpointCatalogSqlLayer.SchemaCreationSql)
                      .Register(
                Singleton.ForSet<ITessagingSqlLayer.IDomainDatabaseFailures>().CreatedBy(() => new MsSqlDomainDatabaseFailures()),
                Singleton.For<ITessagingSqlLayer.IEndpointCatalogSqlLayer>()
                         .CreatedBy((IMsSqlConnectionPool endpointSqlConnection, MsSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new MsSqlEndpointCatalogSqlLayer(endpointSqlConnection, schemaManager, processLocks)),
                Singleton.For<ITessagingSqlLayer.IOutboxSqlLayer>()
                         .CreatedBy((IMsSqlConnectionPool endpointSqlConnection, MsSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) => new MsSqlOutboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, tables)),
                Singleton.For<ITessagingSqlLayer.IInboxSqlLayer>()
                         .CreatedBy((IMsSqlConnectionPool endpointSqlConnection, MsSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) => new MsSqlInboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, tables)),
                Singleton.For<ITessagingSqlLayer.IPeerRegistrySqlLayer>()
                         .CreatedBy((IMsSqlConnectionPool endpointSqlConnection, MsSqlSqlLayerSchemaManager schemaManager, EndpointTableSet tables) => new MsSqlPeerRegistrySqlLayer(endpointSqlConnection, schemaManager, tables)));
   }
}
