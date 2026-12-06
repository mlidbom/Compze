using Compze.DbPool;
using Compze.DbPool.MySql;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.MySql._internal;
using Compze.Sql.Testing;
using Compze.Sql.Testing._internal;
using MySqlConnector;

namespace Compze.Sql.MySql.Testing;

///<summary>Has a root container's named MySQL domain databases, and those of its clones, use test databases from a DbPool:<br/>
/// <c>MySqlTestDatabases()</c>.</summary>
public static class MySqlTestDatabasesRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves MySQL databases for named domain database declarations in this root and its clones, from the DbPool service<br/>
      /// the test project's build property <c>CompzeDbPoolService</c> names, else the one on this machine. Uses the default reservation length<br/>
      /// of <c>IDbPool.MySql()</c>.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MySql.Wiring.MySqlDomainDatabaseRegistrar.MySqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar MySqlTestDatabases(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         RegisterTestDatabases(@this, reservationLength: null, schemas);

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MySql.Wiring.MySqlDomainDatabaseRegistrar.MySqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="reservationLength">How long the pool reserves each database from its first use.</param>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar MySqlTestDatabases(TimeSpan reservationLength, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         RegisterTestDatabases(@this, reservationLength, schemas);
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, TimeSpan? reservationLength, TestDatabaseSchemas schemas) =>
      TestDatabasePools.Register<MySqlConnection>(registrar, () => IDbPool.MySql(reservationLength, closeIdleConnectionsToEachDatabase: ClearCompzesPoolsOn), schemas);

   ///<summary>Closes this process's idle connections in the pools Compze keeps on the database of <paramref name="connectionString"/>: those of<br/>
   /// the connection string Compze derives from it, and of its pools of their own.</summary>
   static void ClearCompzesPoolsOn(string connectionString) => IMySqlConnectionPool.CreateInstance(connectionString).ClearPools();
}
