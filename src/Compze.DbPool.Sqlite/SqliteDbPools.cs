using Compze.DbPool._internal;
using Compze.DbPool.Sqlite._private;

namespace Compze.DbPool.Sqlite;

///<summary>Creates the <see cref="IDbPool"/>s of SQLite databases: <c>IDbPool.Sqlite()</c>, of databases in files, and<br/>
/// <c>IDbPool.SqliteMemory()</c>, of in-memory databases.</summary>
public static class SqliteDbPools
{
   extension(IDbPool)
   {
      ///<summary>A pool of SQLite databases in files, which every pool on this machine shares, whose reservations last<br/>
      /// <paramref name="reservationLength"/>, else 65 seconds, or 10 minutes when a debugger is attached as the pool is created, so that a<br/>
      /// test stopped at a breakpoint keeps its databases.</summary>
      ///<remarks>The files are in the folder the environment variable <c>COMPOSABLE_SQLITE_DATABASE_POOL_BASE_DIRECTORY</c> names, else in<br/>
      /// <c>CompzeDbPool/Sqlite</c> in the temporary folder.</remarks>
      public static IDbPool Sqlite(TimeSpan? reservationLength = null)
      {
         //review-naming: IDbPool.Sqlite, chosen by Claude, 2026-12-05, as DbPool becomes its own fproj.
         return _internal.DbPool.ReservingFrom(length => MachineWideDatabaseLenders.For(new SqliteDbPoolSqlLayer(), length), reservationLength);
      }

      ///<summary>A pool of in-memory SQLite databases, each private to the pool, whose reservations last <paramref name="reservationLength"/>,<br/>
      /// else 65 seconds, or 10 minutes when a debugger is attached as the pool is created.</summary>
      public static IDbPool SqliteMemory(TimeSpan? reservationLength = null)
      {
         //review-naming: IDbPool.SqliteMemory, chosen by Claude, 2026-12-05, as DbPool becomes its own fproj.
         return _internal.DbPool.ReservingFrom(length => MachineWideDatabaseLenders.For(new SqliteMemoryDbPoolSqlLayer(), length), reservationLength);
      }
   }
}
