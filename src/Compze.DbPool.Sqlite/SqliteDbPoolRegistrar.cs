using Compze.Sql.Common._internal;
using Microsoft.Data.Sqlite;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.Sqlite;

public static class SqliteDbPoolRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves SQLite databases for named domain database declarations in this root and its clones.
      /// Uses the default reservation length of <c>IDbPool.Sqlite()</c>.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.Sqlite.Wiring.SqliteDomainDatabaseRegistrar.SqliteDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      public IComponentRegistrar SqliteTestDatabases()
      {
         //review-naming: SqliteTestDatabases selects the pool supplying named domain databases.
         return RegisterTestDatabases(@this, () => IDbPool.Sqlite());
      }

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.Sqlite.Wiring.SqliteDomainDatabaseRegistrar.SqliteDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      public IComponentRegistrar SqliteTestDatabases(TimeSpan reservationLength) =>
         RegisterTestDatabases(@this, () => IDbPool.Sqlite(reservationLength));
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, Func<IDbPool> createPool) =>
      PooledDatabaseConnectionStrings.Register<SqliteConnection, IDbPool>(registrar, createPool,
                                                     pool => reservationName => pool.ConnectionStringFor(reservationName),
                                                     pool => (reservationName, cancellationToken) => pool.ConnectionStringForAsync(reservationName, cancellationToken),
                                                     declareSchemas: null);
}
