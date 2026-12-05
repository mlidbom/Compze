using Compze.DbPool._internal;
using Compze.DbPool.MicrosoftSql._private;
using Compze.DbPool.ServiceClient._internal;

namespace Compze.DbPool.MicrosoftSql;

///<summary>Creates the <see cref="IDbPool"/>s of SQL Server databases: <c>IDbPool.MsSql()</c>.</summary>
public static class MsSqlDbPools
{
   extension(IDbPool)
   {
      ///<summary>A pool of SQL Server databases from the DbPool service the test project's build property <c>CompzeDbPoolService</c> names,<br/>
      /// such as <c>192.168.0.11:7531</c>, else the one on this machine, whose reservations last <paramref name="reservationLength"/>, else<br/>
      /// 65 seconds, or 10 minutes when a debugger is attached as the pool is created, so that a test stopped at a breakpoint keeps its databases.</summary>
      ///<param name="reservationLength">How long the pool reserves each database, from the first call for its reservation name.</param>
      ///<param name="beforeReturningEachDatabase">Runs with the connection string of each database the pool was lent, as the pool is disposed,<br/>
      /// before it returns the database: for a process that connects to it through connection strings of its own, derived from that one, to<br/>
      /// close its idle connections in their pools, as the pool does in the driver's pool for the connection string itself.</param>
      public static IDbPool MsSql(TimeSpan? reservationLength = null, Action<string>? beforeReturningEachDatabase = null)
      {
         //review-naming: IDbPool.MsSql and its beforeReturningEachDatabase, chosen by Claude, 2026-12-05, as DbPool becomes its own fproj.
         return _internal.DbPool.ReservingFrom(length => DbPoolServiceLenders.For(SqlEngine.MicrosoftSql, length, MsSqlDriverPools.Clear, beforeReturningEachDatabase),
                                               reservationLength);
      }
   }
}
