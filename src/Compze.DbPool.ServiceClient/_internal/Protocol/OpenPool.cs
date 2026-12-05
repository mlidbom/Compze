using System.Text.Json.Serialization;
using Compze.DbPool.ServiceClient._private;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>Opens a pool at the DbPool service's <see cref="DbPoolServiceRequest.Engine"/> instance, under the identity<br/>
/// <see cref="DbPoolServiceRequest.PoolId"/>, which the pool chose: a new one for each pool, so that no process inherits another's<br/>
/// reservations. Each of its reservations lasts <see cref="ReservationLength"/>. Opening a pool that is open already, as after an answer<br/>
/// that was lost, opens nothing more.</summary>
sealed class OpenPool : RequestAnsweredWith<PoolOpened>
{
   [JsonConstructor]
   internal OpenPool(SqlEngine engine, Guid poolId, TimeSpan reservationLength) : base(engine, poolId) => ReservationLength = reservationLength;

   ///<summary>How long, from the service's grant, each of the pool's reservations lasts.</summary>
   public TimeSpan ReservationLength { get; }
}
