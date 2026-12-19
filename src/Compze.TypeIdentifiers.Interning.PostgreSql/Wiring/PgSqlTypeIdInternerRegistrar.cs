using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers.Interning.PostgreSql._private;
using Compze.TypeIdentifiers.Sql.Common._internal;
using Compze.TypeIdentifiers.Sql.PostgreSql._internal;
using Compze.TypeIdentifiers.Sql.PostgreSql.Wiring._internal;
using Npgsql;

namespace Compze.TypeIdentifiers.Interning.PostgreSql.Wiring;

public static class PgSqlTypeIdInternerRegistrar
{
   ///<summary>Registers the type-id interner, <see cref="ITypeIdInterner"/>, on the PostgreSQL database that the registered<br/>
   /// <see cref="IPgSqlTypeIdInternerDatabase"/> opens connections to, unless an interner is registered already. It creates its tables<br/>
   /// there before it first uses them, where they don't exist yet.</summary>
   public static IComponentRegistrar PgSqlTypeIdInterner(this IComponentRegistrar registrar)
   {
      if(registrar.IsRegistered<ITypeIdInterner>())
         return registrar;

      return registrar.Register(Singleton.For<IPgSqlConnectionPool>()
                                         .CreatedBy((IPgSqlTypeIdInternerDatabase database) => IPgSqlConnectionPool.CreateInstance(new HostOpenedConnectionSource<NpgsqlConnection, NpgsqlConnectionStringBuilder>(database.OpenConnection, NpgsqlConnection.ClearPool))))
                      .PgSqlSchemaContribution(PgSqlTypeIdInternerPersistence.SchemaCreationStatements)
                      .Register(
         Singleton.For<ITypeIdInternerPersistence>()
                  .CreatedBy((IPgSqlConnectionPool connectionPool, PgSqlSqlLayerSchemaManager schemaManager, TimeProvider clock)
                                => new PgSqlTypeIdInternerPersistence(connectionPool, schemaManager, clock)),
         Singleton.For<ITypeIdInterner>()
                  .CreatedBy((ITypeIdInternerPersistence persistence, ITypeMap typeMap) => TypeIdInterner.For(persistence, typeMap)));
   }
}
