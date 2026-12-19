using Compze.Internals.Logging;
using Compze.Internals.Sql.Common;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Sql.MicrosoftSql.Wiring;
using Layer = Compze.DocumentDb.MicrosoftSql._private.MsSqlDocumentDbSqlLayer;
using Compze.TypeIdentifiers.Interning;

namespace Compze.DocumentDb.MicrosoftSql.Wiring;

///<summary>Registers the SQL of a document db kept in a SQL Server domain database's tables.</summary>
public static class MsSqlDocumentDbRegistrar
{
   ///<summary>Registers, for the document db that <see cref="DocumentDbRegistrar.DocumentDb"/> composes, the SQL of its table in the SQL Server<br/>
   /// domain database this container declares, with <c>MsSqlDomainDatabase(...)</c>, and contributes the table to the database's schema.<br/>
   /// It registers the <see cref="ITypeIdInterner"/> that names the type of each document in the table, unless another sql layer has.</summary>
   public static IComponentRegistrar MsSqlDocumentDbSqlLayer(this IComponentRegistrar registrar)
   {
      SqlWarnings.WriteTo(CompzeLogger.WarningWriterFor(typeof(SqlWarnings)));
      return Layer.RegisterWith(registrar.MsSqlTypeIdInternerOnTheDomainDatabase()
                                         .MsSqlSchemaContribution(Layer.SchemaCreationSql));
   }
}
