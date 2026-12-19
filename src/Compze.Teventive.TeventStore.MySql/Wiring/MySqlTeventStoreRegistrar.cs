using Compze.Internals.Logging;
using Compze.Internals.Sql.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Internals.Sql.MySql.Wiring;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.TypeIdentifiers.Interning;
using Layer = Compze.Teventive.TeventStore.MySql._private.MySqlTeventStoreSqlLayer;
using Compze.Teventive.TeventStore.MySql._private;

namespace Compze.Teventive.TeventStore.MySql.Wiring;

public static class MySqlTeventStoreRegistrar
{
   public static IComponentRegistrar MySqlTeventStoreSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.MySqlTypeIdInternerOnTheDomainDatabase()
                      .MySqlSchemaContribution(Layer.SchemaCreationSql)
                      .Register(
                Singleton.For<MySqlTeventStoreConnectionManager>()
                         .CreatedBy((IMySqlConnectionPool sqlConnectionProvider) => new MySqlTeventStoreConnectionManager(sqlConnectionProvider)),
                Singleton.For<ITeventStoreSqlLayer>()
                         .CreatedBy((MySqlTeventStoreConnectionManager connectionManager, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner) => new Layer(connectionManager, schemaManager, typeIdInterner)));
   }
}
