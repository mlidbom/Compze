using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers.Sql.MicrosoftSql._internal;

namespace Compze.TypeIdentifiers.Sql.MicrosoftSql.Wiring._internal;

static class MsSqlSchemaContributionRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Contributes <paramref name="schemaCreationSql"/> — one feature backend's <see cref="_private.MsSqlSchemaContribution"/> —<br/>
      /// to the schema of the database behind the endpoint's <see cref="IMsSqlConnectionPool"/>, and on the first contribution registers the<br/>
      /// <see cref="MsSqlSqlLayerSchemaManager"/> that creates every contributed schema in a single batch before the database's first use.<br/>
      /// Called by each MS SQL feature backend's registration — never by a composing layer, which stays ignorant of schemas entirely.</summary>
      internal IComponentRegistrar MsSqlSchemaContribution(string schemaCreationSql)
      {
         @this.Register(Singleton.ForSet<_private.MsSqlSchemaContribution>()
                                 .CreatedBy(() => new _private.MsSqlSchemaContribution(schemaCreationSql)));

         return @this.SchemaManagerOnTheFirstContribution();
      }

      ///<summary>Registers the <see cref="MsSqlSqlLayerSchemaManager"/> once.</summary>
      IComponentRegistrar SchemaManagerOnTheFirstContribution()
      {
         if(!@this.IsRegistered<MsSqlSqlLayerSchemaManager>())
         {
            var schemaManager = Singleton.For<MsSqlSqlLayerSchemaManager>().DelegateToParentServiceLocatorWhenCloning();
            @this.Register(schemaManager.CreatedBy((IMsSqlConnectionPool connectionPool, IComponentSet<_private.MsSqlSchemaContribution> contributions)
                                          => new MsSqlSqlLayerSchemaManager(connectionPool, StatementsOf(contributions))));
         }

         return @this;
      }
   }

   static IReadOnlyList<string> StatementsOf(IComponentSet<_private.MsSqlSchemaContribution> contributions) => [..contributions.Select(it => it.SchemaCreationSql)];
}
