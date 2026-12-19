using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.MicrosoftSql._private;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Compze.TypeIdentifiers.Interning;
using Compze.TypeIdentifiers.Interning.MicrosoftSql;
using Compze.TypeIdentifiers.Interning.MicrosoftSql.Wiring;

namespace Compze.Internals.Sql.MicrosoftSql.Wiring;

public static class MsSqlTypeIdInternerOnTheDomainDatabaseRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the type-id interner, <see cref="ITypeIdInterner"/>, on the endpoint's domain database, unless it is registered<br/>
      /// already: the interner opens its connections through the database's <see cref="IMsSqlConnectionPool"/>, and its tables are<br/>
      /// created with the database's schema. Called by each feature backend that stores type ids.</summary>
      public IComponentRegistrar MsSqlTypeIdInternerOnTheDomainDatabase()
      {
         if(@this.IsRegistered<IMsSqlTypeIdInternerDatabase>())
            return @this;

         return @this.Register(Singleton.For<IMsSqlTypeIdInternerDatabase>()
                                        .CreatedBy((IMsSqlConnectionPool domainDatabase, MsSqlSqlLayerSchemaManager schemaManager) => (MsSqlDomainDatabaseOfTheTypeIdInterner)new(domainDatabase, schemaManager)))
                     .MsSqlSchemaContribution(MsSqlTypeIdInternerTables.CreationSql)
                     .MsSqlTypeIdInterner();
      }
   }
}
