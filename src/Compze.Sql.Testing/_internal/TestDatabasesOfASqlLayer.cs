using System.Data.Common;
using Compze.DbPool;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common._internal;
using Compze.Sql.Testing._private;

namespace Compze.Sql.Testing._internal;

///<summary>How a SQL layer's testing package installs a root container's test databases from a DbPool, which supply the root's named domain<br/>
/// databases and those of its clones: through the SQL layer's pool, which <paramref name="createPool"/> creates for a reservation length and a<br/>
/// <see cref="CommitDurability"/>, such as <c>IDbPool.MsSql()</c>,<br/>
/// the connection settings its package gives a database, with <paramref name="withConnectionSettings"/>, its <c>WithConnectionSettings</c>,<br/>
/// and the driver's clearing of its pool of a connection's connection string, <paramref name="clearTheDriversPoolOf"/>, such as<br/>
/// <c>SqlConnection.ClearPool</c>.</summary>
sealed class TestDatabasesOfASqlLayer<TConnection, TSettings>(Func<TimeSpan?, CommitDurability, IDbPool<TConnection>> createPool,
                                                               Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> withConnectionSettings,
                                                               Action<TConnection> clearTheDriversPoolOf)
   where TConnection : DbConnection
   where TSettings : DbConnectionStringBuilder, new()
{
   readonly Func<TimeSpan?, CommitDurability, IDbPool<TConnection>> _createPool = createPool;
   readonly Func<IReservedDatabase<TConnection>, Action<TSettings>, IReservedDatabase<TConnection>> _withConnectionSettings = withConnectionSettings;
   readonly Action<TConnection> _clearTheDriversPoolOf = clearTheDriversPoolOf;

   ///<summary>Installs, in the root <paramref name="registrar"/>, a pool that reserves a database for each named domain database, for<br/>
   /// <paramref name="reservationLength"/>, or the pool's default, with its schema set up as <paramref name="schemas"/> says, its commits waiting<br/>
   /// for the disk as <paramref name="durability"/> says, and its connections opened with <paramref name="connectionSettings"/>, if any.</summary>
   internal IComponentRegistrar RegisterReservingEachDatabase(IComponentRegistrar registrar, TimeSpan? reservationLength, TestDatabaseSchemas schemas, Action<TSettings>? connectionSettings,
                                                              CommitDurability durability) =>
      Register(registrar, reservationLength, durability, (pool, reservationName) => pool.DatabaseFor(reservationName),
               declareSchemas: schemas == TestDatabaseSchemas.SetUpByThePool ? pool => pool.DeclareSchema : null,
               connectionSettings);

   ///<summary>Installs, in the root <paramref name="registrar"/>, a pool that joins the database another process's pool shares through<br/>
   /// <paramref name="sharedReservation"/> for the named domain database <paramref name="databaseName"/>, and reserves a database of its own<br/>
   /// for each other one. The databases' users create their schemas, their commits wait for the disk as <paramref name="durability"/> says, the<br/>
   /// durability the sharing pool asked for, and their connections open with <paramref name="connectionSettings"/>, if any.</summary>
   internal IComponentRegistrar RegisterJoiningTheDatabaseOfAnotherProcess(IComponentRegistrar registrar, string databaseName, SharedReservation sharedReservation, Action<TSettings>? connectionSettings,
                                                                          CommitDurability durability) =>
      Register(registrar, reservationLength: null, durability,
               (pool, reservationName) => reservationName == databaseName ? pool.DatabaseFor(sharedReservation) : pool.DatabaseFor(reservationName),
               declareSchemas: null,
               connectionSettings);

   IComponentRegistrar Register(IComponentRegistrar registrar,
                                TimeSpan? reservationLength,
                                CommitDurability durability,
                                Func<IDbPool<TConnection>, string, IReservedDatabase<TConnection>> databaseFor,
                                Func<IDbPool<TConnection>, Action<string, IReadOnlyList<string>>>? declareSchemas,
                                Action<TSettings>? connectionSettings)
   {
      return PooledDatabases.Register<TConnection, IDbPool<TConnection>, IDbPool>(registrar,
                                                                                 () => _createPool(reservationLength, durability),
                                                                                 pool => reservationName => SourceOf(databaseFor(pool, reservationName)),
                                                                                 declareSchemas);

      ConnectionSource SourceOf(IReservedDatabase<TConnection> database)
      {
         var source = new ReservedDatabaseConnectionSource<TConnection, TSettings>(database, _withConnectionSettings, _clearTheDriversPoolOf);
         return connectionSettings is null ? source : source.WithConnectionSettings(connectionSettings);
      }
   }
}
