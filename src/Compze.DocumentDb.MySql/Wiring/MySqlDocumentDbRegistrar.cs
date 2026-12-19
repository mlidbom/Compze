using Compze.Internals.Logging;
using Compze.Internals.Sql.Common;
using Compze.DocumentDb._internal.SqlLayer;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Internals.Sql.MySql.Wiring;
using Layer = Compze.DocumentDb.MySql._private.MySqlDocumentDbSqlLayer;

namespace Compze.DocumentDb.MySql.Wiring;

public static class MySqlDocumentDbRegistrar
{
   public static IComponentRegistrar MySqlDocumentDbSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.MySqlTypeIdInternerOnTheDomainDatabase()
                      .MySqlSchemaContribution(Layer.SchemaCreationSql)
                      .Register(
                Singleton.For<IDocumentDbSqlLayer>()
                         .CreatedBy((IMySqlConnectionPool connectionProvider, MySqlSqlLayerSchemaManager schemaManager) => new Layer(connectionProvider, schemaManager)));
   }
}
