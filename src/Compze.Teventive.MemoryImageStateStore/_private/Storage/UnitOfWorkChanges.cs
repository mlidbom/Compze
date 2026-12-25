using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>What one unit of work changes in its store, for each storage to write its part of: the new and changed taggregates, and those deleted.</summary>
sealed class UnitOfWorkChanges
{
   readonly IReadOnlyList<TaggregateSnapshot> _saved;
   readonly IReadOnlyList<(Type TaggregateClass, EntityId Id)> _deleted;

   internal UnitOfWorkChanges(IReadOnlyList<TaggregateSnapshot> saved, IReadOnlyList<(Type TaggregateClass, EntityId Id)> deleted)
   {
      _saved = saved;
      _deleted = deleted;
   }

   ///<summary>The new and changed taggregates of the classes <paramref name="storage"/> stores.</summary>
   internal IReadOnlyList<TaggregateSnapshot> GetSnapshotsToSave(ITaggregateStorage storage) => [.._saved.Where(it => storage.TaggregateClasses.Contains(it.TaggregateClass))];

   ///<summary>The deleted taggregates of the classes <paramref name="storage"/> stores.</summary>
   internal IReadOnlyList<EntityId> GetIdsToDelete(ITaggregateStorage storage) => [.._deleted.Where(it => storage.TaggregateClasses.Contains(it.TaggregateClass)).Select(it => it.Id)];
}
