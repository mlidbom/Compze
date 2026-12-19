using Compze.Internals.Logging;
using Compze.Sql.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.Common.ProcessLocks;
using Compze.Sql.Common.TestPools;
using Compze.Sql.MySql.Connections;
using Compze.Sql.MySql.Schema;
using Compze.Sql.MySql.Wiring;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Endpoints;
using Compze.TypeIdentifiers.Interning;
using Compze.Tessaging.MySql._private;

namespace Compze.Tessaging.MySql.Wiring;

public static class MySqlTessagingRegistrar
{
   public static IComponentRegistrar MySqlTessagingSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.MySqlTypeIdInternerOnTheDomainDatabase()
                      .MySqlDatabaseProcessLocks()
                      .NumberEndpointTablesWhenPooled((PooledDomainDatabase database, EndpointId endpoint) => database.NumberOfAnEndpointJoining(endpoint.Value))
                      .CreateTheSchemaManagerAsTheEndpointIsBuilt<MySqlSqlLayerSchemaManager>()
                      .MySqlSchemaContribution((EndpointTableSet tables) => MySqlInboxSqlLayer.SchemaCreationSql(tables))
                      .MySqlSchemaContribution((EndpointTableSet tables) => MySqlOutboxSqlLayer.SchemaCreationSql(tables))
                      .MySqlSchemaContribution((EndpointTableSet tables) => MySqlPeerRegistrySqlLayer.SchemaCreationSql(tables))
                      .MySqlSchemaContribution(MySqlEndpointCatalogSqlLayer.SchemaCreationSql)
                      .Register(
                Singleton.ForSet<ITessagingSqlLayer.IDomainDatabaseFailures>().CreatedBy(() => new MySqlDomainDatabaseFailures()),
                Singleton.For<ITessagingSqlLayer.IEndpointCatalogSqlLayer>()
                         .CreatedBy((IMySqlConnectionPool endpointSqlConnection, MySqlSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new MySqlEndpointCatalogSqlLayer(endpointSqlConnection, schemaManager, processLocks)),
                Singleton.For<ITessagingSqlLayer.IOutboxSqlLayer>()
                         .CreatedBy((IMySqlConnectionPool endpointSqlConnection, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) => new MySqlOutboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, tables)),
                Singleton.For<ITessagingSqlLayer.IInboxSqlLayer>()
                         .CreatedBy((IMySqlConnectionPool endpointSqlConnection, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) => new MySqlInboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, tables)),
                Singleton.For<ITessagingSqlLayer.IPeerRegistrySqlLayer>()
                         .CreatedBy((IMySqlConnectionPool endpointSqlConnection, MySqlSqlLayerSchemaManager schemaManager, EndpointTableSet tables) => new MySqlPeerRegistrySqlLayer(endpointSqlConnection, schemaManager, tables)));
   }
}
