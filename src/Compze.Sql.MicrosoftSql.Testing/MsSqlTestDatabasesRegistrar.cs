using Compze.DbPool;
using Compze.DbPool.MicrosoftSql;
using Compze.DependencyInjection.Abstractions;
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
      ///<param name="connectionSettings">Settings of the driver's for the connections to the databases, such as a <c>Max Pool Size</c>, set on its<br/>
      /// empty connection string builder. The pool decides the server, the database and the login.</param>
      ///<param name="durability">Whether a commit to the databases returns before or after the server has it on disk:<br/>
      /// <see cref="CommitDurability.Fastest"/>, the fastest the DbPool service can give, unless given. A performance test that measures what production would see asks for <see cref="CommitDurability.Full"/>.</param>
      public IComponentRegistrar MsSqlTestDatabases(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool, Action<SqlConnectionStringBuilder>? connectionSettings = null,
                                                   CommitDurability durability = CommitDurability.Fastest) =>
         TestDatabases.RegisterReservingEachDatabase(@this, reservationLength: null, schemas, connectionSettings, durability);

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MicrosoftSql.Wiring.MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="reservationLength">How long the pool reserves each database from its first use.</param>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      ///<param name="connectionSettings">Settings of the driver's for the connections to the databases, such as a <c>Max Pool Size</c>, set on its<br/>
      /// empty connection string builder. The pool decides the server, the database and the login.</param>
      ///<param name="durability">Whether a commit to the databases returns before or after the server has it on disk:<br/>
      /// <see cref="CommitDurability.Fastest"/>, the fastest the DbPool service can give, unless given. A performance test that measures what production would see asks for <see cref="CommitDurability.Full"/>.</param>
      public IComponentRegistrar MsSqlTestDatabases(TimeSpan reservationLength, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool, Action<SqlConnectionStringBuilder>? connectionSettings = null,
                                                   CommitDurability durability = CommitDurability.Fastest) =>
         TestDatabases.RegisterReservingEachDatabase(@this, reservationLength, schemas, connectionSettings, durability);

      ///<summary>Has the named SQL Server domain database <paramref name="databaseName"/> of this root and its clones use the database another<br/>
      /// process's DbPool shares through <paramref name="sharedReservation"/>, which this root's own pool joins: a test that runs code in another<br/>
      /// process on its database. The pool reserves a database of its own for each other named domain database. The databases' users create<br/>
      /// their schemas, as production does. Dispose the root before the other process's pool.</summary>
      ///<remarks>Call on the root before the named domain database's declaration, <see cref="Compze.Sql.MicrosoftSql.Wiring.MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase(IComponentRegistrar, string)"/>.</remarks>
      ///<param name="databaseName">The name of the named domain database that uses the shared one.</param>
      ///<param name="sharedReservation">The reservation the other process's database shares, as its <c>SharedWithAnotherProcess()</c> gives it.</param>
      ///<param name="connectionSettings">Settings of the driver's for the connections to the database, such as a <c>Max Pool Size</c>, set on its<br/>
      /// empty connection string builder. The pool decides the server, the database and the login.</param>
      ///<param name="durability">Whether a commit to the databases returns before or after the server has it on disk: the durability the<br/>
      /// other process's pool asked for, <see cref="CommitDurability.Fastest"/> unless given.</param>
      public IComponentRegistrar MsSqlTestDatabaseSharedByAnotherProcess(string databaseName, SharedReservation sharedReservation, Action<SqlConnectionStringBuilder>? connectionSettings = null,
                                                                   CommitDurability durability = CommitDurability.Fastest) =>
         TestDatabases.RegisterJoiningTheDatabaseOfAnotherProcess(@this, databaseName, sharedReservation, connectionSettings, durability);
   }

   static readonly TestDatabasesOfASqlLayer<SqlConnection, SqlConnectionStringBuilder> TestDatabases = new(IDbPool.MsSql, (database, settings) => database.WithConnectionSettings(settings), SqlConnection.ClearPool);
}
