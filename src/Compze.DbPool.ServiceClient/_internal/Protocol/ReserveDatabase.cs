using Compze.Tessaging.TessageTypes;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>Asks the DbPool service for an empty database reserved for the pool <see cref="PoolId"/> under <see cref="ReservationName"/>.<br/>
/// A pool holds one database for each reservation name, so asking again, as after a reply that was lost, gets the same database.</summary>
sealed class ReserveDatabase : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<DatabaseReserved>
{
   internal ReserveDatabase(SqlEngine engine, Guid poolId, string reservationName)
   {
      Engine = engine;
      PoolId = poolId;
      ReservationName = reservationName;
   }

   public SqlEngine Engine { get; private set; }
   public Guid PoolId { get; private set; }
   public string ReservationName { get; private set; } = string.Empty;

   ReserveDatabase() {}
}
