using Compze.DbPool._internal;
using Compze.DbPool.ServiceClient._private;

namespace Compze.DbPool.ServiceClient._internal;

///<summary>Creates the <see cref="IDatabaseLender"/>s of the PostgreSQL, MySQL and SQL Server providers: their pools reserve their databases<br/>
/// from the DbPool service of this process: <see cref="ConfiguredDbPoolService"/>.</summary>
static class DbPoolServiceLenders
{
   ///<summary>The lender of a pool on <paramref name="engine"/> whose reservations last <paramref name="reservationLength"/>. Before it returns<br/>
   /// each database it was lent, it runs <paramref name="beforeReturningEachDatabase"/>, the pool's creator's, then<br/>
   /// <paramref name="clearDriverPools"/>, which closes this process's idle connections in the driver's pool for the database's connection string.</summary>
   internal static IDatabaseLender For(SqlEngine engine, TimeSpan reservationLength, Action<string> clearDriverPools, Action<string>? beforeReturningEachDatabase) =>
      new DbPoolServiceLender(DbPoolServiceConnection.To(ConfiguredDbPoolService.OfThisProcess), engine, reservationLength,
                              connectionString =>
                              {
                                 beforeReturningEachDatabase?.Invoke(connectionString);
                                 clearDriverPools(connectionString);
                              });
}
