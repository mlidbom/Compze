using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.TestPools;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;

namespace Compze.Internals.Sql.PostgreSql.Wiring;

public static class PgSqlSchemaContributionRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Contributes <paramref name="schemaCreationStatements"/> — one feature backend's <see cref="_private.PgSqlSchemaContribution"/> —<br/>
      /// to the schema of the database behind the endpoint's <see cref="IPgSqlConnectionPool"/>, and on the first contribution registers the<br/>
      /// <see cref="PgSqlSqlLayerSchemaManager"/> that creates every contributed schema before the database's first use.<br/>
      /// Called by each PostgreSQL feature backend's registration — never by a composing layer, which stays ignorant of schemas entirely.</summary>
      public IComponentRegistrar PgSqlSchemaContribution(IReadOnlyList<string> schemaCreationStatements)
      {
         @this.Register(Singleton.ForSet<_private.PgSqlSchemaContribution>()
                                 .CreatedBy(() => new _private.PgSqlSchemaContribution(schemaCreationStatements)));

         return @this.SchemaManagerOnTheFirstContribution();
      }

      ///<summary>The overload for schema-creation statements that only exist once the container can say what the tables are named —<br/>
      /// e.g. Tessaging's per-endpoint prefixed table-set: <paramref name="schemaCreationStatements"/> is invoked at resolution time<br/>
      /// with the container's <typeparamref name="TTableNames"/>.</summary>
      public IComponentRegistrar PgSqlSchemaContribution<TTableNames>(Func<TTableNames, IReadOnlyList<string>> schemaCreationStatements) where TTableNames : class
      {
         @this.Register(Singleton.ForSet<_private.PgSqlSchemaContribution>()
                                 .CreatedBy((TTableNames tableNames) => new _private.PgSqlSchemaContribution(schemaCreationStatements(tableNames))));

         return @this.SchemaManagerOnTheFirstContribution();
      }

      ///<summary>Registers the <see cref="PgSqlSqlLayerSchemaManager"/> once. When the container's domain database comes from a test database<br/>
      /// pool that sets the schema up, the manager hands the contributed statements to the pool as it is created, and has none left to run.</summary>
      IComponentRegistrar SchemaManagerOnTheFirstContribution()
      {
         if(!@this.IsRegistered<PgSqlSqlLayerSchemaManager>())
         {
            var schemaManager = Singleton.For<PgSqlSqlLayerSchemaManager>().DelegateToParentServiceLocatorWhenCloning();
            @this.Register(@this.IsRegistered<PooledDomainDatabase>()
                              ? schemaManager.CreatedBy((IPgSqlConnectionPool connectionPool, IComponentSet<_private.PgSqlSchemaContribution> contributions, PooledDomainDatabase database)
                                                           => new PgSqlSqlLayerSchemaManager(connectionPool, database.StatementsLeftToTheContainer(StatementsOf(contributions))))
                              : schemaManager.CreatedBy((IPgSqlConnectionPool connectionPool, IComponentSet<_private.PgSqlSchemaContribution> contributions)
                                                           => new PgSqlSqlLayerSchemaManager(connectionPool, StatementsOf(contributions))));
         }

         return @this;
      }
   }

   static IReadOnlyList<string> StatementsOf(IComponentSet<_private.PgSqlSchemaContribution> contributions) => [..contributions.SelectMany(it => it.SchemaCreationStatements)];
}
