using Compze.Internals.Logging;
using Compze.Sql.Common;
using Compze.DocumentDb._internal.SqlLayer;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.MySql._internal;
using Layer = Compze.DocumentDb.MySql._private.MySqlDocumentDbSqlLayer;
using Compze.Sql.MySql.Wiring._internal;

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
