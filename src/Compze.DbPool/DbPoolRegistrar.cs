using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE;

namespace Compze.DbPool;

public static class DbPoolRegistrar
{
   ///<summary>Registers a <see cref="Compze.DbPool.DbPool"/> whose reservations last 65 seconds, or 10 minutes when a debugger is attached as it<br/>
   /// is registered, so that a test stopped at a breakpoint keeps its databases. <see cref="DbPool(IComponentRegistrar, TimeSpan)"/> says what<br/>
   /// a reservation is.</summary>
   public static IComponentRegistrar DbPool(this IComponentRegistrar registrar) =>
      registrar.DbPool(DefaultReservationLength);

   ///<summary>Registers a <see cref="Compze.DbPool.DbPool"/>, which hands out empty databases for tests, as a singleton whose reservations each last<br/>
   /// <paramref name="reservationLength"/>. Its PostgreSQL, MySQL and SQL Server databases come from the DbPool service that the environment<br/>
   /// variable <c>COMPOSABLE_DBPOOL_SERVICE</c> names, such as <c>threadripper:7531</c>, or else from the one <see cref="DbPoolServiceAddress.OnThisMachine"/>.</summary>
   ///<remarks>The first time a pool is asked for the database of a reservation name, by <see cref="Compze.DbPool.DbPool.ConnectionStringFor"/>,<br/>
   /// it reserves a database, and keeps it until the pool is disposed: for SQLite, one of the databases that every pool on the machine shares;<br/>
   /// for PostgreSQL, MySQL and SQL Server, one that the DbPool service lends, which the pools of every machine using it share. For the length of the<br/>
   /// reservation, counted from that first call, no other pool takes the database. Once it has passed, another pool may reserve the database<br/>
   /// and reset it, even while it is still in use, so <see cref="Compze.DbPool.DbPool.Dispose"/> throws if the pool still held it.<br/>
   /// So a reservation should last longer than the pool is used, and be short enough that the databases of a pool that is never disposed<br/>
   /// soon come back to the other pools.</remarks>
   public static IComponentRegistrar DbPool(this IComponentRegistrar registrar, TimeSpan reservationLength)
   {
      Contract.Argument.Assert(reservationLength > TimeSpan.Zero);
      return Compze.DbPool.DbPool.RegisterWith(registrar, reservationLength, service: null);
   }

   ///<summary>Like <see cref="DbPool(IComponentRegistrar)"/>, with the PostgreSQL, MySQL and SQL Server databases from the DbPool service at<br/>
   /// <paramref name="service"/>, whatever <c>COMPOSABLE_DBPOOL_SERVICE</c> says: an address from the application's own settings, such as<br/>
   /// <c>DbPoolServiceAddress.Parse(settings.DbPoolService)</c>. SQLite's pools use no service.</summary>
   public static IComponentRegistrar DbPool(this IComponentRegistrar registrar, DbPoolServiceAddress service) =>
      registrar.DbPool(DefaultReservationLength, service);

   ///<summary>Like <see cref="DbPool(IComponentRegistrar, TimeSpan)"/>, with the PostgreSQL, MySQL and SQL Server databases from the DbPool service<br/>
   /// at <paramref name="service"/>, whatever <c>COMPOSABLE_DBPOOL_SERVICE</c> says. SQLite's pools use no service.</summary>
   public static IComponentRegistrar DbPool(this IComponentRegistrar registrar, TimeSpan reservationLength, DbPoolServiceAddress service)
   {
      Contract.Argument.Assert(reservationLength > TimeSpan.Zero);
      Contract.Argument.NotNull(service);
      return Compze.DbPool.DbPool.RegisterWith(registrar, reservationLength, service);
   }

   static TimeSpan DefaultReservationLength => System.Diagnostics.Debugger.IsAttached ? 10.Minutes() : 65.Seconds();
}
