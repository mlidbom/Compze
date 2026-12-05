using Compze.Tessaging.TessageTypes;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>Asks the DbPool service for a new pool on its <see cref="Engine"/> instance: the identity under which a <see cref="IDbPool"/><br/>
/// reserves its databases there, each for <see cref="ReservationLength"/>. The service issues the identity, so no process can<br/>
/// inherit another's reservations, as one with a reused process id could.</summary>
sealed class OpenPool : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<PoolOpened>
{
   internal OpenPool(SqlEngine engine, TimeSpan reservationLength)
   {
      Engine = engine;
      ReservationLength = reservationLength;
   }

   public SqlEngine Engine { get; private set; }

   ///<summary>How long, from the service's grant, each of the pool's reservations lasts.</summary>
   public TimeSpan ReservationLength { get; private set; }

   OpenPool() {}
}
