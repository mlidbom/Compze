using Compze.Sql.Common._internal;
using Npgsql;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.PostgreSql;

public static class PgSqlDbPoolRegistrar
{
   public static IComponentRegistrar PgSqlDbPoolSqlLayer(this IComponentRegistrar registrar) =>
      PostgreSql._private.PgSqlDbPoolSqlLayer.RegisterWith(registrar);

   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves PostgreSQL databases for named domain database declarations in this root and its clones.
      /// Uses the default reservation length of <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar)"/>.</summary>
      public IComponentRegistrar PgSqlTestDatabases()
      {
         //review-naming: PgSqlTestDatabases selects the pool supplying named domain databases.
         return RegisterTestDatabases(@this, registrar => registrar.DbPool());
      }

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use. Dispose the root after its clones.</summary>
      public IComponentRegistrar PgSqlTestDatabases(TimeSpan reservationLength) =>
         RegisterTestDatabases(@this, registrar => registrar.DbPool(reservationLength));
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, Action<IComponentRegistrar> registerPool) =>
      PooledDatabaseConnectionStrings.Register<NpgsqlConnection, DbPool>(registrar, registerPool, pool => pool.ConnectionStringFor)
                                     .PgSqlDbPoolSqlLayer();
}
