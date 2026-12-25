using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.SystemBX;
using Compze.Threading.Tasks;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The storages of one memory image state store, each of which persists the taggregate classes declared for it: none, for a store that<br/>
/// holds its taggregates in memory only.</summary>
sealed class TaggregateStorages : IAsyncDisposable
{
   readonly IReadOnlyList<ITaggregateStorage> _storages;
   readonly IReadOnlyDictionary<Type, ITaggregateStorage> _storageByClass;

   ///<summary><paramref name="storages"/>, in the order a unit of work prepares its writes to them.</summary>
   internal TaggregateStorages(IReadOnlyList<ITaggregateStorage> storages)
   {
      _storages = storages;
      _storageByClass = storages.SelectMany(storage => storage.TaggregateClasses.Select(taggregateClass => (taggregateClass, storage)))
                                .ToDictionary(it => it.taggregateClass, it => it.storage);
   }

   ///<summary>Whether the store persists nothing.</summary>
   internal bool IsEmpty => _storages.Count == 0;

   ///<summary>Every taggregate stored, of every storage.</summary>
   ///<remarks>The storages load one after another, each on every loading thread, and take their locks in the same order in every memory image,<br/>
   /// so two that wait for each other's storages can't deadlock.</remarks>
   internal IReadOnlyList<TaggregateSnapshot> LoadAll()
   {
      if(_storages is [var onlyStorage]) return onlyStorage.LoadAll();
      List<TaggregateSnapshot> loaded = [.._storages.SelectMany(it => it.LoadAll())];
      AssertNoSharedIds(loaded);
      return loaded;
   }

   ///<summary>Asserts that no two of <paramref name="loaded"/> have the same id, which each storage asserts of its own taggregates only.</summary>
   static void AssertNoSharedIds(IReadOnlyList<TaggregateSnapshot> loaded)
   {
      var loadedById = new Dictionary<EntityId, TaggregateSnapshot>(loaded.Count);
      foreach(var taggregate in loaded)
         State.Assert(loadedById.TryAdd(taggregate.Id, taggregate),
                      $"Two storages of the memory image state store hold taggregate {taggregate.Id}: one as a {loadedById[taggregate.Id].TaggregateClass.FullName}, the other as a {taggregate.TaggregateClass.FullName}.");
   }

   ///<summary>As <see cref="ITaggregateStorage.HasSameState"/>, of the storage that <paramref name="loaded"/> was loaded from.</summary>
   internal bool HasSameState(TaggregateSnapshot loaded, object heldSnapshot) => _storageByClass[loaded.TaggregateClass].HasSameState(loaded, heldSnapshot);

   ///<summary>Has each storage write anew those of <paramref name="everything"/> that it stores, as one commit of its own.</summary>
   internal void WriteAll(IReadOnlyList<TaggregateSnapshot> everything)
   {
      foreach(var storage in _storages) storage.WriteAll([..everything.Where(it => _storageByClass[it.TaggregateClass] == storage)]);
   }

   ///<summary>A unit of work's writes to the storages, none prepared yet.</summary>
   internal UnitOfWorkWrites CreateUnitOfWorkWrites() => new(_storages);

   ///<summary>Disposes every storage, one after another, in the order a unit of work prepares its writes to them. So a unit of work that has<br/>
   /// prepared its write to one storage as disposing begins still prepares it to the next, and commits.</summary>
   public async ValueTask DisposeAsync() =>
      await FailureGatherer.RunEachAsync("Several storages of the memory image state store failed to dispose.",
                                         _storages.Select<ITaggregateStorage, Func<Task>>(storage => async () => await storage.DisposeAsync().caf())).caf();
}
