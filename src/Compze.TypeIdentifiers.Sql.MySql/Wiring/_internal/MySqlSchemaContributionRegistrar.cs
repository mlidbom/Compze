using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers.Sql.MySql._internal;

namespace Compze.TypeIdentifiers.Sql.MySql.Wiring._internal;

static class MySqlSchemaContributionRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Contributes <paramref name="schemaCreationSql"/> — one feature backend's <see cref="_private.MySqlSchemaContribution"/> —<br/>
      /// to the schema of the database behind the endpoint's <see cref="IMySqlConnectionPool"/>, and on the first contribution registers the<br/>
      /// <see cref="MySqlSqlLayerSchemaManager"/> that creates every contributed schema in a single batch before the database's first use.<br/>
      /// Called by each MySQL feature backend's registration — never by a composing layer, which stays ignorant of schemas entirely.</summary>
      internal IComponentRegistrar MySqlSchemaContribution(string schemaCreationSql)
      {
         @this.Register(Singleton.ForSet<_private.MySqlSchemaContribution>()
                                 .CreatedBy(() => new _private.MySqlSchemaContribution(schemaCreationSql)));

         return @this.SchemaManagerOnTheFirstContribution();
      }

      ///<summary>Registers the <see cref="MySqlSqlLayerSchemaManager"/> once.</summary>
      IComponentRegistrar SchemaManagerOnTheFirstContribution()
      {
         if(!@this.IsRegistered<MySqlSqlLayerSchemaManager>())
         {
            var schemaManager = Singleton.For<MySqlSqlLayerSchemaManager>().DelegateToParentServiceLocatorWhenCloning();
            @this.Register(schemaManager.CreatedBy((IMySqlConnectionPool connectionPool, IComponentSet<_private.MySqlSchemaContribution> contributions)
                                          => new MySqlSqlLayerSchemaManager(connectionPool, StatementsOf(contributions))));
         }

         return @this;
      }
   }

   static IReadOnlyList<string> StatementsOf(IComponentSet<_private.MySqlSchemaContribution> contributions) => [..contributions.Select(it => it.SchemaCreationSql)];
}
