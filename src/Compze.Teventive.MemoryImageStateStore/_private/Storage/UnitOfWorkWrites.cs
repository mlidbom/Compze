using Compze.Threading.Tasks;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>One unit of work's writes to the storages of its store, one to each, of the changed taggregates that storage stores. They are<br/>
/// prepared in the storages' order, and commit, or are discarded, together with the unit of work.</summary>
sealed class UnitOfWorkWrites
{
   readonly IReadOnlyList<ITaggregateStorage> _storages;
   readonly Dictionary<ITaggregateStorage, IPreparedWrite> _prepared = new();

   internal UnitOfWorkWrites(IReadOnlyList<ITaggregateStorage> storages) => _storages = storages;

   ///<summary>Whether every storage's write is prepared.</summary>
   internal bool ArePrepared => _prepared.Count == _storages.Count;

   ///<summary>Whether any storage writes in the unit of work's transaction, so that <see cref="PrepareAsync"/> prepares its write.</summary>
   internal bool HasTransactionalStorage => _storages.OfType<ITransactionalTaggregateStorage>().Any();

   ///<summary>Prepares <paramref name="changes"/> in each storage that writes in the unit of work's transaction, without blocking a thread:<br/>
   /// see <see cref="ITransactionalTaggregateStorage"/>.</summary>
   internal async Task PrepareAsync(UnitOfWorkChanges changes)
   {
      foreach(var storage in _storages.OfType<ITransactionalTaggregateStorage>())
         _prepared.Add(storage, await storage.PrepareAsync(changes.GetSnapshotsToSave(storage), changes.GetIdsToDelete(storage)).caf());
   }

   ///<summary>Prepares <paramref name="changes"/> in each storage in which <see cref="PrepareAsync"/> didn't.</summary>
   internal void Prepare(UnitOfWorkChanges changes)
   {
      foreach(var storage in _storages.Where(it => !_prepared.ContainsKey(it)))
         _prepared.Add(storage, storage.Prepare(changes.GetSnapshotsToSave(storage), changes.GetIdsToDelete(storage)));
   }

   internal void Commit()
   {
      foreach(var write in _prepared.Values) write.Commit();
   }

   ///<summary>Discards the writes that were prepared, which may be only some, when preparing one failed.</summary>
   internal void Discard()
   {
      foreach(var write in _prepared.Values) write.Discard();
   }

   internal void InDoubt(TaggregateMemoryImageStateStore store)
   {
      foreach(var write in _prepared.Values) write.InDoubt(store);
   }

   internal void Complete()
   {
      foreach(var write in _prepared.Values) write.Complete();
   }
}
