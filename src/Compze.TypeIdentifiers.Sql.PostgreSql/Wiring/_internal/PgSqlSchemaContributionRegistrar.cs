using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers.Sql.PostgreSql._internal;

namespace Compze.TypeIdentifiers.Sql.PostgreSql.Wiring._internal;

static class PgSqlSchemaContributionRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Contributes <paramref name="schemaCreationStatements"/> — one feature backend's <see cref="_private.PgSqlSchemaContribution"/> —<br/>
      /// to the schema of the database behind the endpoint's <see cref="IPgSqlConnectionPool"/>, and on the first contribution registers the<br/>
      /// <see cref="PgSqlSqlLayerSchemaManager"/> that creates every contributed schema before the database's first use.<br/>
      /// Called by each PostgreSQL feature backend's registration — never by a composing layer, which stays ignorant of schemas entirely.</summary>
      internal IComponentRegistrar PgSqlSchemaContribution(IReadOnlyList<string> schemaCreationStatements)
      {
         @this.Register(Singleton.ForSet<_private.PgSqlSchemaContribution>()
                                 .CreatedBy(() => new _private.PgSqlSchemaContribution(schemaCreationStatements)));

         return @this.SchemaManagerOnTheFirstContribution();
      }

      ///<summary>Registers the <see cref="PgSqlSqlLayerSchemaManager"/> once.</summary>
      IComponentRegistrar SchemaManagerOnTheFirstContribution()
      {
         if(!@this.IsRegistered<PgSqlSqlLayerSchemaManager>())
         {
            var schemaManager = Singleton.For<PgSqlSqlLayerSchemaManager>().DelegateToParentServiceLocatorWhenCloning();
            @this.Register(schemaManager.CreatedBy((IPgSqlConnectionPool connectionPool, IComponentSet<_private.PgSqlSchemaContribution> contributions)
                                          => new PgSqlSqlLayerSchemaManager(connectionPool, StatementsOf(contributions))));
         }

         return @this;
      }
   }

   static IReadOnlyList<string> StatementsOf(IComponentSet<_private.PgSqlSchemaContribution> contributions) => [..contributions.SelectMany(it => it.SchemaCreationStatements)];
}
