using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Sql.MicrosoftSql.Wiring;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql.Wiring;
using Layer = Compze.DocumentDb.MicrosoftSql._private.MsSqlDocumentDbSqlLayer;

using Compze.DocumentDb.MicrosoftSql._private;

namespace Compze.DocumentDb.MicrosoftSql.Wiring;

///<summary>Registers the SQL Server backend for the document db composed by <see cref="DocumentDbRegistrar.DocumentDb"/>.</summary>
public static class MsSqlDocumentDbRegistrar
{
   ///<summary>Contributes the document table to the domain database's schema.<br/>
   /// Declare the database first with <c>MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar MsSqlDocumentDbSqlLayer(this IComponentRegistrar registrar) =>
      Layer.RegisterWith(registrar.MsSqlTypeIdInterner()
                                  .MsSqlSchemaContribution(Layer.SchemaCreationSql))
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy(() => new MsSqlDocumentDbMigrator()));
}
