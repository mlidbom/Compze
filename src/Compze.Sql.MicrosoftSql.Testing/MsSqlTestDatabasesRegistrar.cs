using Compze.DbPool;
using Compze.DbPool.MicrosoftSql;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Sql.Testing;
using Compze.Sql.Testing._internal;
using Microsoft.Data.SqlClient;

namespace Compze.Sql.MicrosoftSql.Testing;

///<summary>Has a root container's named SQL Server domain databases, and those of its clones, use test databases from a DbPool:<br/>
/// <c>MsSqlTestDatabases()</c>.</summary>
public static class MsSqlTestDatabasesRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves SQL Server databases for named domain database declarations in this root and its clones, from the DbPool service<br/>
      /// the test project's build property <c>CompzeDbPoolService</c> names, else the one on this machine. Uses the default reservation length<br/>
      /// of <c>IDbPool.MsSql()</c>.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MicrosoftSql.Wiring.MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar MsSqlTestDatabases(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         RegisterTestDatabases(@this, reservationLength: null, schemas);

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MicrosoftSql.Wiring.MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="reservationLength">How long the pool reserves each database from its first use.</param>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar MsSqlTestDatabases(TimeSpan reservationLength, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         RegisterTestDatabases(@this, reservationLength, schemas);
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, TimeSpan? reservationLength, TestDatabaseSchemas schemas) =>
      TestDatabasePools.Register<SqlConnection>(registrar, () => IDbPool.MsSql(reservationLength, closeIdleConnectionsToEachDatabase: ClearCompzesPoolsOn), schemas);

   ///<summary>Closes this process's idle connections in the pools Compze keeps on the database of <paramref name="connectionString"/>: those of<br/>
   /// the connection string Compze derives from it, and of its pools of their own.</summary>
   static void ClearCompzesPoolsOn(string connectionString) => IMsSqlConnectionPool.CreateInstance(connectionString).ClearPools();
}
