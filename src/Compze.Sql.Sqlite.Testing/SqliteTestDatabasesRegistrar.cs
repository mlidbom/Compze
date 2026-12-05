using Compze.DbPool;
using Compze.DbPool.Sqlite;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Testing;
using Compze.Sql.Testing._internal;
using Microsoft.Data.Sqlite;

namespace Compze.Sql.Sqlite.Testing;

///<summary>Has a root container's named SQLite domain databases, and those of its clones, use SQLite databases in files, which every pool on this machine shares, from a DbPool:<br/>
/// <c>SqliteTestDatabases()</c>.</summary>
public static class SqliteTestDatabasesRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves SQLite databases in files, which every pool on this machine shares for named domain database declarations in this root and its clones. Uses the default reservation length<br/>
      /// of <c>IDbPool.Sqlite()</c>. Their users create their schemas, as in production.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.Sqlite.Wiring.SqliteDomainDatabaseRegistrar.SqliteDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      public IComponentRegistrar SqliteTestDatabases() => RegisterTestDatabases(@this, reservationLength: null);

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.Sqlite.Wiring.SqliteDomainDatabaseRegistrar.SqliteDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      public IComponentRegistrar SqliteTestDatabases(TimeSpan reservationLength) => RegisterTestDatabases(@this, reservationLength);
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, TimeSpan? reservationLength) =>
      TestDatabasePools.Register<SqliteConnection>(registrar, () => IDbPool.Sqlite(reservationLength), TestDatabaseSchemas.CreatedByTheirUsers);
}
