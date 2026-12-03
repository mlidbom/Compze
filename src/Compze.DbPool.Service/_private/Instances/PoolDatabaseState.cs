namespace Compze.DbPool.Service._private.Instances;

///<summary>Where a <see cref="PoolDatabase"/> is in its life: <c>Ready → Reserved → NeedsReset → Preparing → Ready</c>, with<br/>
/// <c>Preparing</c> also the state of a database being created. A database whose reservation expired, whose reset or creation failed,<br/>
/// or that an earlier ownership of the instance left, is <c>Retired</c> for good: its name is never lent again, and it is dropped once no<br/>
/// connection to it is open.</summary>
enum PoolDatabaseState
{
   Ready,
   Reserved,
   NeedsReset,
   Preparing,
   Retired
}
