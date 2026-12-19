using Compze.Internals.Logging;
using Compze.Sql.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.Common.ProcessLocks;
using Compze.Sql.Common.TestPools;
using Compze.Sql.PostgreSql.Connections;
using Compze.Sql.PostgreSql.Schema;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Endpoints;
using Compze.TypeIdentifiers.Interning;
using Compze.Tessaging.PostgreSql._private;

namespace Compze.Tessaging.PostgreSql.Wiring;

public static class PgSqlTessagingRegistrar
{
   public static IComponentRegistrar PgSqlTessagingSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.PgSqlTypeIdInternerOnTheDomainDatabase()
                      .PgSqlDatabaseProcessLocks()
                      .NumberEndpointTablesWhenPooled((PooledDomainDatabase database, EndpointId endpoint) => database.NumberOfAnEndpointJoining(endpoint.Value))
                      .CreateTheSchemaManagerAsTheEndpointIsBuilt<PgSqlSqlLayerSchemaManager>()
                      .PgSqlSchemaContribution((EndpointTableSet tables) => PgSqlInboxSqlLayer.SchemaCreationStatements(tables))
                      .PgSqlSchemaContribution((EndpointTableSet tables) => PgSqlOutboxSqlLayer.SchemaCreationStatements(tables))
                      .PgSqlSchemaContribution((EndpointTableSet tables) => PgSqlPeerRegistrySqlLayer.SchemaCreationStatements(tables))
                      .PgSqlSchemaContribution(PgSqlEndpointCatalogSqlLayer.SchemaCreationStatements)
                      .Register(
                Singleton.ForSet<ITessagingSqlLayer.IDomainDatabaseFailures>().CreatedBy(() => new PgSqlDomainDatabaseFailures()),
                Singleton.For<ITessagingSqlLayer.IEndpointCatalogSqlLayer>()
                         .CreatedBy((IPgSqlConnectionPool endpointSqlConnection, PgSqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new PgSqlEndpointCatalogSqlLayer(endpointSqlConnection, schemaManager, processLocks)),
                Singleton.For<ITessagingSqlLayer.IOutboxSqlLayer>()
                         .CreatedBy((IPgSqlConnectionPool endpointSqlConnection, PgSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) => new PgSqlOutboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, tables)),
                Singleton.For<ITessagingSqlLayer.IInboxSqlLayer>()
                         .CreatedBy((IPgSqlConnectionPool endpointSqlConnection, PgSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) => new PgSqlInboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, tables)),
                Singleton.For<ITessagingSqlLayer.IPeerRegistrySqlLayer>()
                         .CreatedBy((IPgSqlConnectionPool endpointSqlConnection, PgSqlSqlLayerSchemaManager schemaManager, EndpointTableSet tables) => new PgSqlPeerRegistrySqlLayer(endpointSqlConnection, schemaManager, tables)));
   }
}
