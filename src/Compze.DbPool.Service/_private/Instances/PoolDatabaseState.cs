namespace Compze.DbPool.Service._private.Instances;

///<summary>Where a <see cref="PoolDatabase"/> is in its life: <c>Ready → Reserved → NeedsReset → Preparing → Ready</c>, with<br/>
/// <c>Preparing</c> also the state of a database being created, and <c>NeedsReset</c> the first state of one an earlier ownership of the<br/>
/// instance left. A database whose reservation expired, or whose reset or creation failed, is <c>Retired</c>: the ownership never lends it<br/>
/// again, and drops it once no connection to it is open.</summary>
enum PoolDatabaseState
{
   Ready,
   Reserved,
   NeedsReset,
   Preparing,
   Retired
}
