using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.DocumentDb._internal.SqlLayer;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;
using Compze.Internals.Sql.PostgreSql.Wiring;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.PostgreSql.Wiring;
using Layer = Compze.DocumentDb.PostgreSql._private.PgSqlDocumentDbSqlLayer;

using Compze.DocumentDb.PostgreSql._private;

namespace Compze.DocumentDb.PostgreSql.Wiring;

///<summary>Registers the PostgreSQL backend for the document db composed by <see cref="DocumentDbRegistrar.DocumentDb"/>.</summary>
public static class PgSqlDocumentDbRegistrar
{
   ///<summary>Contributes the document table to the domain database's schema, and migrates the stored documents in a migration of the<br/>
   /// database's serialized data.<br/>
   /// Declare the database first with <c>PgSqlDomainDatabaseRegistrar.PgSqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar PgSqlDocumentDbSqlLayer(this IComponentRegistrar registrar) =>
      registrar.PgSqlTypeIdInterner()
               .PgSqlSchemaContribution(Layer.SchemaCreationStatements)
               .Register(
         Singleton.For<IDocumentDbSqlLayer>()
                  .CreatedBy((IPgSqlConnectionPool connectionProvider, PgSqlSqlLayerSchemaManager schemaManager) => new Layer(connectionProvider, schemaManager)))
               .DocumentTableMigration()
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy((DocumentTableMigration documents) => new PgSqlDocumentDbMigrator(documents)));
}
