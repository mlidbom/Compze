using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.MySql._internal;
using Compze.TypeIdentifiers.Interning.MySql._private;
using Compze.Sql.MySql.Wiring._internal;

namespace Compze.TypeIdentifiers.Interning.MySql.Wiring;

public static class MySqlTypeIdInternerRegistrar
{
   public static IComponentRegistrar MySqlTypeIdInterner(this IComponentRegistrar registrar)
   {
      if(registrar.IsRegistered<ITypeIdInterner>())
         return registrar;

      return registrar.MySqlSchemaContribution(MySqlTypeIdInternerPersistence.SchemaCreationSql)
                      .Register(
         Singleton.For<ITypeIdInternerPersistence>()
                  .CreatedBy((IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager, TimeProvider clock)
                                => new MySqlTypeIdInternerPersistence(connectionPool, schemaManager, clock)),
         Singleton.For<ITypeIdInterner>()
                  .CreatedBy((ITypeIdInternerPersistence persistence, ITypeMap typeMap) => TypeIdInterner.For(persistence, typeMap)));
   }
}
