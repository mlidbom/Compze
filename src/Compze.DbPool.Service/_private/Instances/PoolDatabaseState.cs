namespace Compze.DbPool.Service._private.Instances;

///<summary>Where a <see cref="PoolDatabase"/> is in its life: <c>Ready → Reserved → NeedsReset → Preparing → Ready</c> for an empty one,<br/>
/// and <c>NeedsEmptying</c> in place of <c>NeedsReset</c> for one set up with tables. <c>Preparing</c> is also the state of a database being<br/>
/// created or set up, and <c>NeedsReset</c> the first state of one an earlier ownership of the instance left. A database whose reservation expired, or whose reset or creation failed, is <c>Retired</c>: the ownership never lends it<br/>
/// again, and drops it once no connection to it is open.</summary>
enum PoolDatabaseState
{
   Ready,
   Reserved,
   NeedsReset,
   NeedsEmptying,
   Preparing,
   Retired
}
