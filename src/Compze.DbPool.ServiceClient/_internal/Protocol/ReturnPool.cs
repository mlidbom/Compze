using System.Text.Json.Serialization;
using Compze.DbPool.ServiceClient._private;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>Returns every database the pool <see cref="DbPoolServiceRequest.PoolId"/> holds, and closes the pool: it reserves nothing more.<br/>
/// Returning a pool again, as after an answer that was lost, changes nothing and gets the same answer.</summary>
sealed class ReturnPool : RequestAnsweredWith<PoolReturned>
{
   [JsonConstructor]
   internal ReturnPool(SqlEngine engine, Guid poolId) : base(engine, poolId) {}
}
