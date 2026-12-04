using Compze.Sql.Common._internal;
using MySqlConnector;
using Compze.DbPool.MySql._private;
using Compze.DbPool.ServiceClient._internal;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.MySql;

public static class MySqlDbPoolRegistrar
{
   ///<summary>Has the pools of this container reserve MySQL databases from a DbPool service: the one the pool's registration names, as<br/>
   /// <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar, DbPoolServiceAddress)"/> does, or else the one the environment variable<br/>
   /// <c>COMPOSABLE_DBPOOL_SERVICE</c> names, or else the one on this machine.</summary>
   public static IComponentRegistrar MySqlDbPoolSqlLayer(this IComponentRegistrar registrar)
   {
      //review-naming: MySqlDbPoolSqlLayer names no SQL layer any more, since the service does what the layer did. Kept so that existing calls keep their meaning.
      return DbPoolServiceLenders.RegisterWith(registrar, SqlEngine.MySql, MySqlBorrowersConnectionString.From);
   }

   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves MySQL databases for named domain database declarations in this root and its clones.
      /// Uses the default reservation length of <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar)"/>.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MySql.Wiring.MySqlDomainDatabaseRegistrar.MySqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar MySqlTestDatabases(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool)
      {
         //review-naming: MySqlTestDatabases selects the pool supplying named domain databases.
         return RegisterTestDatabases(@this, registrar => registrar.DbPool(), schemas);
      }

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MySql.Wiring.MySqlDomainDatabaseRegistrar.MySqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="reservationLength">How long the pool reserves each database from its first use.</param>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar MySqlTestDatabases(TimeSpan reservationLength, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         RegisterTestDatabases(@this, registrar => registrar.DbPool(reservationLength), schemas);
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, Action<IComponentRegistrar> registerPool, TestDatabaseSchemas schemas) =>
      PooledDatabaseConnectionStrings.Register<MySqlConnection, DbPool>(registrar, registerPool,
                                                     pool => reservationName => pool.ConnectionStringFor(reservationName),
                                                     pool => (reservationName, cancellationToken) => pool.ConnectionStringForAsync(reservationName, cancellationToken),
                                                     setsUpTheSchemas: schemas == TestDatabaseSchemas.SetUpByThePool)
                                     .MySqlDbPoolSqlLayer();
}
