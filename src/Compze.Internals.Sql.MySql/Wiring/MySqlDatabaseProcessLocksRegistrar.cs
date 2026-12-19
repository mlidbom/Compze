using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;

namespace Compze.Internals.Sql.MySql.Wiring;

public static class MySqlDatabaseProcessLocksRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers the <see cref="IDatabaseProcessLocks"/> of the MySQL domain database behind the endpoint's<br/>
      /// <see cref="IMySqlConnectionPool"/>, and contributes their holder table to its schema, unless they are registered already: called by<br/>
      /// each feature backend's registration that takes such a lock, so that several may.</summary>
      public IComponentRegistrar MySqlDatabaseProcessLocks()
      {
         if(@this.IsRegistered<IDatabaseProcessLocks>()) return @this;
         return @this.MySqlSchemaContribution(_private.MySqlDatabaseProcessLocks.SchemaCreationSql)
                     .Register(Singleton.For<IDatabaseProcessLocks>()
                                        .CreatedBy((IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager, TimeProvider clock) => new _private.MySqlDatabaseProcessLocks(connectionPool, schemaManager, clock)));
      }
   }
}
