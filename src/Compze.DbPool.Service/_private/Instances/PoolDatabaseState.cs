namespace Compze.DbPool.Service._private.Instances;

///<summary>Where a <see cref="PoolDatabase"/> is in its life: <c>Ready → Reserved → NeedsReset → Preparing → Ready</c>, with<br/>
/// <c>Preparing</c> also the state of a database being created. A database whose reservation expired, or whose reset or creation failed<br/>
/// or has an unknown outcome, is <c>Retired</c> for good: its name is never lent again, and it is dropped once no connection to it is open.<br/>
/// A <c>Dropped</c> database stays in the reservation table, so that no database is ever given its name again: a borrower whose<br/>
/// reservation ended may still hold its connection string.</summary>
enum PoolDatabaseState
{
   Ready,
   Reserved,
   NeedsReset,
   Preparing,
   Retired,
   Dropped
}
