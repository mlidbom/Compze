using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.DocumentDb._internal.SqlLayer;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Internals.Sql.MySql.Wiring;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.MySql.Wiring;
using Layer = Compze.DocumentDb.MySql._private.MySqlDocumentDbSqlLayer;

using Compze.DocumentDb.MySql._private;

namespace Compze.DocumentDb.MySql.Wiring;

///<summary>Registers the MySQL backend for the document db composed by <see cref="DocumentDbRegistrar.DocumentDb"/>.</summary>
public static class MySqlDocumentDbRegistrar
{
   ///<summary>Contributes the document table to the domain database's schema, and migrates the stored documents in a migration of the<br/>
   /// database's serialized data.<br/>
   /// Declare the database first with <c>MySqlDomainDatabaseRegistrar.MySqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar MySqlDocumentDbSqlLayer(this IComponentRegistrar registrar) =>
      registrar.MySqlTypeIdInterner()
               .MySqlSchemaContribution(Layer.SchemaCreationSql)
               .Register(
         Singleton.For<IDocumentDbSqlLayer>()
                  .CreatedBy((IMySqlConnectionPool connectionProvider, MySqlSqlLayerSchemaManager schemaManager) => new Layer(connectionProvider, schemaManager)))
               .DocumentTableMigration()
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy((DocumentTableMigration documents) => new MySqlDocumentDbMigrator(documents)));
}
