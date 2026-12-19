using Compze.Internals.Logging;
using Compze.Internals.Sql.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Compze.Internals.Sql.MicrosoftSql.Wiring;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.TypeIdentifiers.Interning;
using Layer = Compze.Teventive.TeventStore.MicrosoftSql._private.MsSqlTeventStoreSqlLayer;
using Compze.Teventive.TeventStore.MicrosoftSql._private;

namespace Compze.Teventive.TeventStore.MicrosoftSql.Wiring;

public static class MsSqlTeventStoreRegistrar
{
   public static IComponentRegistrar MsSqlTeventStoreSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.MsSqlTypeIdInternerOnTheDomainDatabase()
                      .MsSqlSchemaContribution(Layer.SchemaCreationSql)
                      .Register(
                Singleton.For<MsSqlTeventStoreConnectionManager>()
                         .CreatedBy((IMsSqlConnectionPool sqlConnectionProvider) => new MsSqlTeventStoreConnectionManager(sqlConnectionProvider)),
                Singleton.For<ITeventStoreSqlLayer>()
                         .CreatedBy((MsSqlTeventStoreConnectionManager connectionManager, MsSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner) => new Layer(connectionManager, schemaManager, typeIdInterner)));
   }
}
