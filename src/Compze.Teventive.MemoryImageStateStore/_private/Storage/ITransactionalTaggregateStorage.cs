using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>A storage that writes a unit of work's taggregates in a database that the unit of work's transaction holds, such as the domain<br/>
/// database's tables: the transaction's rollback undoes the write, whenever it comes. So it can prepare the write asynchronously, just<br/>
/// before an asynchronous unit of work commits, without blocking a thread while it writes, though the transaction may roll back meanwhile, as at<br/>
/// its timeout. Another storage prepares only as the transaction prepares, which nothing interrupts.</summary>
interface ITransactionalTaggregateStorage : ITaggregateStorage
{
   ///<summary>As <see cref="ITaggregateStorage.Prepare"/>, without blocking a thread while it writes.</summary>
   Task<IPreparedWrite> PrepareAsync(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete);
}
