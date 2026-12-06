using System.Data.Common;
using Compze.DbPool;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Common._internal;
using Compze.Sql.Testing._private;

namespace Compze.Sql.Testing._internal;

///<summary>How a SQL layer's testing package installs a root container's test databases from a DbPool, which supply the root's named domain<br/>
/// databases and those of its clones: through the SQL layer's pool, which <paramref name="createPool"/> creates, such as <c>IDbPool.MsSql()</c>,<br/>
/// and the connection settings its package gives a database, with <paramref name="withConnectionSettings"/>, its <c>WithConnectionSettings</c>.</summary>
sealed class TestDatabasesOfASqlLayer<TConnection, TSettings>(Func<TimeSpan?, IDbPool<TConnection>> createPool,
                                                               Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> withConnectionSettings)
   where TConnection : DbConnection
   where TSettings : DbConnectionStringBuilder, new()
{
   readonly Func<TimeSpan?, IDbPool<TConnection>> _createPool = createPool;
   readonly Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> _withConnectionSettings = withConnectionSettings;

   ///<summary>Installs, in the root <paramref name="registrar"/>, a pool that reserves a database for each named domain database, for<br/>
   /// <paramref name="reservationLength"/>, or the pool's default, with its schema set up as <paramref name="schemas"/> says, and its connections<br/>
   /// opened with <paramref name="connectionSettings"/>, if any.</summary>
   internal IComponentRegistrar RegisterReservingEachDatabase(IComponentRegistrar registrar, TimeSpan? reservationLength, TestDatabaseSchemas schemas, Action<TSettings>? connectionSettings) =>
      Register(registrar, reservationLength, (pool, reservationName) => pool.DatabaseFor(reservationName),
               declareSchemas: schemas == TestDatabaseSchemas.SetUpByThePool ? pool => pool.DeclareSchema : null,
               connectionSettings);

   ///<summary>Installs, in the root <paramref name="registrar"/>, a pool that joins the database another process's pool shares through<br/>
   /// <paramref name="sharedReservation"/>, for the root's one named domain database, <paramref name="databaseName"/>, whose users create its<br/>
   /// schema, with its connections opened with <paramref name="connectionSettings"/>, if any.</summary>
   internal IComponentRegistrar RegisterJoiningTheDatabaseOfAnotherProcess(IComponentRegistrar registrar, string databaseName, SharedReservation sharedReservation, Action<TSettings>? connectionSettings) =>
      Register(registrar, reservationLength: null,
               (pool, reservationName) => reservationName == databaseName
                                             ? pool.DatabaseFor(sharedReservation)
                                             : throw new InvalidOperationException($"This root's test database pool joins only the database another process shares, as the named domain database '{databaseName}': it has none for '{reservationName}'."),
               declareSchemas: null,
               connectionSettings);

   IComponentRegistrar Register(IComponentRegistrar registrar,
                                TimeSpan? reservationLength,
                                Func<IDbPool<TConnection>, string, IReservedDatabase<TConnection>> databaseFor,
                                Func<IDbPool<TConnection>, Action<string, IReadOnlyList<string>>>? declareSchemas,
                                Action<TSettings>? connectionSettings)
   {
      return PooledDatabases.Register<TConnection, IDbPool<TConnection>, IDbPool>(registrar,
                                                                                 () => _createPool(reservationLength),
                                                                                 pool => reservationName => SourceOf(databaseFor(pool, reservationName)),
                                                                                 declareSchemas);

      ConnectionSource SourceOf(IReservedDatabase<TConnection> database)
      {
         var source = new ReservedDatabaseConnectionSource<TConnection, TSettings>(database, _withConnectionSettings);
         return connectionSettings is null ? source : source.With(connectionSettings);
      }
   }
}
