using Compze.Sql.Common._internal;
using MySqlConnector;
using Compze.Sql.MySql._internal;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.MySql;

public static class MySqlDbPoolRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves MySQL databases for named domain database declarations in this root and its clones.
      /// Uses the default reservation length of <c>IDbPool.MySql()</c>.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MySql.Wiring.MySqlDomainDatabaseRegistrar.MySqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar MySqlTestDatabases(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool)
      {
         //review-naming: MySqlTestDatabases selects the pool supplying named domain databases.
         return RegisterTestDatabases(@this, reservationLength: null, schemas);
      }

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MySql.Wiring.MySqlDomainDatabaseRegistrar.MySqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="reservationLength">How long the pool reserves each database from its first use.</param>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar MySqlTestDatabases(TimeSpan reservationLength, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         RegisterTestDatabases(@this, reservationLength, schemas);
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, TimeSpan? reservationLength, TestDatabaseSchemas schemas) =>
      PooledDatabaseConnectionStrings.Register<MySqlConnection, IDbPool>(registrar, () => IDbPool.MySql(reservationLength, ClearCompzesPoolsOn),
                                                     pool => reservationName => pool.ConnectionStringFor(reservationName),
                                                     pool => (reservationName, cancellationToken) => pool.ConnectionStringForAsync(reservationName, cancellationToken),
                                                     declareSchemas: schemas == TestDatabaseSchemas.SetUpByThePool ? pool => pool.DeclareSchema : null);

   ///<summary>Closes this process's idle connections in the pools Compze keeps on the database of <paramref name="connectionString"/>: those of<br/>
   /// the connection string Compze derives from it, and of its pools of their own.</summary>
   static void ClearCompzesPoolsOn(string connectionString) => IMySqlConnectionPool.CreateInstance(connectionString).ClearPools();
}
