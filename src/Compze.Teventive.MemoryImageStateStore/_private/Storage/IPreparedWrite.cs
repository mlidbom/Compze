namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>A write that <see cref="ITaggregateStorage.Prepare"/> has prepared, waiting for its unit of work to complete.</summary>
interface IPreparedWrite
{
   ///<summary>Makes the write. Called when the unit of work commits, and must not fail for any reason that preparing could have found.</summary>
   void Commit();

   ///<summary>Abandons the write. Called when the unit of work rolls back.</summary>
   void Discard();

   ///<summary>If the storage may already have changed, stops <paramref name="store"/> until it has recovered the committed state.</summary>
   void InDoubt(TaggregateMemoryImageStateStore store) {}

   ///<summary>The unit of work has completed: committed, rolled back, or with its outcome in doubt, when neither <see cref="Commit"/> nor<br/>
   /// <see cref="Discard"/> is called. The write can no longer land, so disposing the storage may release its lock: see <see cref="StorageLock"/>.<br/>
   /// Called once, last, whatever happened before.</summary>
   void Complete();
}
