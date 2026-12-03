using Compze.Tessaging.TessageTypes;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>Returns every database the pool <see cref="PoolId"/> holds, and closes the pool: it reserves nothing more. Returning a pool again,<br/>
/// as after a reply that was lost, changes nothing and gets the same answer.</summary>
sealed class ReturnPool : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<PoolReturned>
{
   internal ReturnPool(SqlEngine engine, Guid poolId)
   {
      Engine = engine;
      PoolId = poolId;
   }

   public SqlEngine Engine { get; private set; }
   public Guid PoolId { get; private set; }

   ReturnPool() {}
}
