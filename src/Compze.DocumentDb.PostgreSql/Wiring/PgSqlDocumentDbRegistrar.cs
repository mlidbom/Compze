using Compze.Internals.Logging;
using Compze.Sql.Common;
using Compze.DocumentDb._internal.SqlLayer;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.PostgreSql._internal;
using Layer = Compze.DocumentDb.PostgreSql._private.PgSqlDocumentDbSqlLayer;
using Compze.Sql.PostgreSql.Wiring._internal;

namespace Compze.DocumentDb.PostgreSql.Wiring;

public static class PgSqlDocumentDbRegistrar
{
   public static IComponentRegistrar PgSqlDocumentDbSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return registrar.PgSqlTypeIdInternerOnTheDomainDatabase()
                      .PgSqlSchemaContribution(Layer.SchemaCreationStatements)
                      .Register(
                Singleton.For<IDocumentDbSqlLayer>()
                         .CreatedBy((IPgSqlConnectionPool connectionProvider, PgSqlSqlLayerSchemaManager schemaManager) => new Layer(connectionProvider, schemaManager)));
   }
}
