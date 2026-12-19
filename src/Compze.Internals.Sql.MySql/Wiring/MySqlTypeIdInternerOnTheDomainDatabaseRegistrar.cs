using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.MySql._private;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.TypeIdentifiers.Interning;
using Compze.TypeIdentifiers.Interning.MySql;
using Compze.TypeIdentifiers.Interning.MySql.Wiring;

namespace Compze.Internals.Sql.MySql.Wiring;

public static class MySqlTypeIdInternerOnTheDomainDatabaseRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the type-id interner, <see cref="ITypeIdInterner"/>, on the endpoint's domain database, unless it is registered<br/>
      /// already: the interner opens its connections through the database's <see cref="IMySqlConnectionPool"/>, and its tables are<br/>
      /// created with the database's schema. Called by each feature backend that stores type ids.</summary>
      public IComponentRegistrar MySqlTypeIdInternerOnTheDomainDatabase()
      {
         if(@this.IsRegistered<IMySqlTypeIdInternerDatabase>())
            return @this;

         return @this.Register(Singleton.For<IMySqlTypeIdInternerDatabase>()
                                        .CreatedBy((IMySqlConnectionPool domainDatabase, MySqlSqlLayerSchemaManager schemaManager) => (MySqlDomainDatabaseOfTheTypeIdInterner)new(domainDatabase, schemaManager)))
                     .MySqlSchemaContribution(MySqlTypeIdInternerTables.CreationSql)
                     .MySqlTypeIdInterner();
      }
   }
}
