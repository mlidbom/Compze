using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.PostgreSql._private;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;
using Compze.TypeIdentifiers.Interning;
using Compze.TypeIdentifiers.Interning.PostgreSql;
using Compze.TypeIdentifiers.Interning.PostgreSql.Wiring;

namespace Compze.Internals.Sql.PostgreSql.Wiring;

public static class PgSqlTypeIdInternerOnTheDomainDatabaseRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the type-id interner, <see cref="ITypeIdInterner"/>, on the endpoint's domain database, unless it is registered<br/>
      /// already: the interner opens its connections through the database's <see cref="IPgSqlConnectionPool"/>, and its tables are<br/>
      /// created with the database's schema. Called by each feature backend that stores type ids.</summary>
      public IComponentRegistrar PgSqlTypeIdInternerOnTheDomainDatabase()
      {
         if(@this.IsRegistered<IPgSqlTypeIdInternerDatabase>())
            return @this;

         return @this.Register(Singleton.For<IPgSqlTypeIdInternerDatabase>()
                                        .CreatedBy((IPgSqlConnectionPool domainDatabase, PgSqlSqlLayerSchemaManager schemaManager) => (PgSqlDomainDatabaseOfTheTypeIdInterner)new(domainDatabase, schemaManager)))
                     .PgSqlSchemaContribution(PgSqlTypeIdInternerTables.CreationStatements)
                     .PgSqlTypeIdInterner();
      }
   }
}
