namespace Compze.DbPool.Service._private.Instances;

///<summary>Where a <see cref="PoolDatabase"/> is in its life: <c>Ready → Reserved → NeedsReset → Preparing → Ready</c> for an empty one, and<br/>
/// <c>Ready → Reserved → BeingChecked → NeedsEmptying → Preparing → Ready</c> for one set up with tables, whose catalog is compared with the one<br/>
/// it had right after its set-up as its pool returns it: <c>NeedsReset</c> in place of <c>NeedsEmptying</c> when they differ. <c>Preparing</c> is<br/>
/// also the state of a database being created or set up, and <c>NeedsReset</c> the first state of one an earlier ownership of the instance left.<br/>
/// A database whose reservation expired, or whose reset, check or creation failed, is <c>Retired</c>: the ownership never lends it again, and<br/>
/// drops it once no connection to it is open.</summary>
enum PoolDatabaseState
{
   Ready,
   Reserved,
   BeingChecked,
   NeedsReset,
   NeedsEmptying,
   Preparing,
   Retired
}
