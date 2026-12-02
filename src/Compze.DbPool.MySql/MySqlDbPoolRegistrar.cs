using Compze.Sql.Common._internal;
using MySqlConnector;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.MySql;

public static class MySqlDbPoolRegistrar
{
   public static IComponentRegistrar MySqlDbPoolSqlLayer(this IComponentRegistrar registrar) =>
      MySql._private.MySqlDbPoolSqlLayer.RegisterWith(registrar);

   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves MySQL databases for named domain database declarations in this root and its clones.
      /// Uses the default reservation length of <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar)"/>.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MySql.Wiring.MySqlDomainDatabaseRegistrar.MySqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      public IComponentRegistrar MySqlTestDatabases()
      {
         //review-naming: MySqlTestDatabases selects the pool supplying named domain databases.
         return RegisterTestDatabases(@this, registrar => registrar.DbPool());
      }

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MySql.Wiring.MySqlDomainDatabaseRegistrar.MySqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      public IComponentRegistrar MySqlTestDatabases(TimeSpan reservationLength) =>
         RegisterTestDatabases(@this, registrar => registrar.DbPool(reservationLength));
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, Action<IComponentRegistrar> registerPool) =>
      PooledDatabaseConnectionStrings.Register<MySqlConnection, DbPool>(registrar, registerPool, pool => reservationName => pool.ConnectionStringFor(reservationName))
                                     .MySqlDbPoolSqlLayer();
}
