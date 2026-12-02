using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Sqlite._internal;
using Compze.TypeIdentifiers.Interning.Sqlite._private;
using Compze.Sql.Sqlite.Wiring._internal;

namespace Compze.TypeIdentifiers.Interning.Sqlite.Wiring;

public static class SqliteTypeIdInternerRegistrar
{
   ///<summary>Registers the type-id interner of the SQLite domain database this container declares, unless an interner is<br/>
   /// registered already. Its database is an auxiliary database of the domain database: Accounts.TypeIdInterner.sqlite beside<br/>
   /// Accounts.sqlite, or the connection string named Accounts.TypeIdInterner for a domain database declared by the connection<br/>
   /// string name Accounts. Each SQLite SQL layer that stores type ids registers it, so a composition doesn't need to.</summary>
   public static IComponentRegistrar SqliteTypeIdInterner(this IComponentRegistrar registrar)
   {
      //review-naming: SqliteTypeIdInterner(), now without parameters, as MsSqlTypeIdInterner() is: it replaces
      //   SqliteTypeIdInterner(SqliteDomainDatabase) and SqliteTypeIdInterner(string).
      if(registrar.IsRegistered<ITypeIdInterner>())
         return registrar;

      return registrar.SqliteAuxiliaryDatabaseConnectionPool<ISqliteTypeIdInternerConnectionPool>(ISqliteTypeIdInternerConnectionPool.AuxiliaryDatabaseName,
                                                                                                    getConnectionString => new ISqliteTypeIdInternerConnectionPool.Pool(getConnectionString))
                      .Register(
                          Singleton.For<ITypeIdInternerPersistence>()
                                   .CreatedBy((ISqliteTypeIdInternerConnectionPool connectionPool) =>
                                                 new SqliteTypeIdInternerPersistence(connectionPool, new SqliteSqlLayerSchemaManager(connectionPool, [SqliteTypeIdInternerPersistence.SchemaCreationSql]))),
                          Singleton.For<ITypeIdInterner>()
                                   .CreatedBy((ITypeIdInternerPersistence persistence, ITypeMap typeMap) => TypeIdInterner.For(persistence, typeMap)));
   }
}
