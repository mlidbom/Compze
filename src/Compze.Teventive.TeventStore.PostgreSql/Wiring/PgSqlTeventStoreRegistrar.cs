using Compze.Internals.Logging;
using Compze.Internals.Sql.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;
using Compze.Internals.Sql.PostgreSql.Wiring;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.TypeIdentifiers.Interning;
using Layer = Compze.Teventive.TeventStore.PostgreSql._private.PgSqlTeventStoreSqlLayer;
using Compze.Teventive.TeventStore.PostgreSql._private;

namespace Compze.Teventive.TeventStore.PostgreSql.Wiring;

public static class PgSqlTeventStoreRegistrar
{
   public static IComponentRegistrar PgSqlTeventStoreSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.PgSqlTypeIdInternerOnTheDomainDatabase()
                      .PgSqlSchemaContribution(Layer.SchemaCreationStatements)
                      .Register(
                Singleton.For<PgSqlTeventStoreConnectionManager>()
                         .CreatedBy((IPgSqlConnectionPool sqlConnectionProvider) => new PgSqlTeventStoreConnectionManager(sqlConnectionProvider)),
                Singleton.For<ITeventStoreSqlLayer>()
                         .CreatedBy((PgSqlTeventStoreConnectionManager connectionManager, PgSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner) => new Layer(connectionManager, schemaManager, typeIdInterner)));
   }
}
