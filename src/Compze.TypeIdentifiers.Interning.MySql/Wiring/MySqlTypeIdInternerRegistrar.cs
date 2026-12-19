using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers.Interning.MySql._private;
using Compze.TypeIdentifiers.Sql.Common._internal;
using Compze.TypeIdentifiers.Sql.MySql._internal;
using Compze.TypeIdentifiers.Sql.MySql.Wiring._internal;
using MySqlConnector;

namespace Compze.TypeIdentifiers.Interning.MySql.Wiring;

public static class MySqlTypeIdInternerRegistrar
{
   ///<summary>Registers the type-id interner, <see cref="ITypeIdInterner"/>, on the MySQL database that the registered<br/>
   /// <see cref="IMySqlTypeIdInternerDatabase"/> opens connections to, unless an interner is registered already. It creates its tables<br/>
   /// there before it first uses them, where they don't exist yet.</summary>
   public static IComponentRegistrar MySqlTypeIdInterner(this IComponentRegistrar registrar)
   {
      if(registrar.IsRegistered<ITypeIdInterner>())
         return registrar;

      return registrar.Register(Singleton.For<IMySqlConnectionPool>()
                                         .CreatedBy((IMySqlTypeIdInternerDatabase database) => IMySqlConnectionPool.CreateInstance(new HostOpenedConnectionSource<MySqlConnection, MySqlConnectionStringBuilder>(database.OpenConnection, MySqlConnection.ClearPool))))
                      .MySqlSchemaContribution(MySqlTypeIdInternerPersistence.SchemaCreationSql)
                      .Register(
         Singleton.For<ITypeIdInternerPersistence>()
                  .CreatedBy((IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager, TimeProvider clock)
                                => new MySqlTypeIdInternerPersistence(connectionPool, schemaManager, clock)),
         Singleton.For<ITypeIdInterner>()
                  .CreatedBy((ITypeIdInternerPersistence persistence, ITypeMap typeMap) => TypeIdInterner.For(persistence, typeMap)));
   }
}
