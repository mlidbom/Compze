using System.Collections.Concurrent;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Teventive.TaggregateStores;
using Compze.Threading;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Indexes;

///<summary>What the memory image state store needs of each of its indexes: to file what it loads, to compute, when a unit of work prepares, how<br/>
/// the unit of work's taggregates are to be filed, which runs the consumer's function from state to keys and so may fail, and to<br/>
/// apply that when the unit of work commits, which can't fail.</summary>
interface ITaggregateIndexMaintenance
{
   ///<summary>Creates a replacement index for <paramref name="loaded"/>: every taggregate the load<br/>
   /// restored.</summary>
   IIndexReplacement CreateReplacement(IReadOnlyList<ITaggregate> loaded);

   IPreparedIndexChange Prepare(IReadOnlyList<(EntityId Id, ITaggregate? NewState)> changedTaggregates);
}

///<summary>How an index files the taggregates a unit of work changed, computed when it prepared, and applied when it commits.</summary>
interface IPreparedIndexChange
{
   void Apply();
}

sealed partial class TaggregateIndex<TTaggregate, TKey> : ITaggregateIndex<TTaggregate, TKey>, ITaggregateIndexMaintenance
   where TTaggregate : class, ITaggregate where TKey : notnull
{
   readonly TaggregateMemoryImageStateStore _store;
   readonly Func<TTaggregate, IEnumerable<TKey>> _keySelector;

   //Read without a lock: a key's array is replaced whole when a commit changes it, never changed in place, so a lookup outside a
   //unit of work returns it as it is, allocating nothing.
   volatile ConcurrentDictionary<TKey, ITaggregateReference<TTaggregate>[]> _committedReferencesByKey = new(); //Replaced whole when the store loads everything.
   readonly IMonitor _indexUpdateMonitor = IMonitor.New();                                                          //Serializes the commits' changes to the arrays, each of which reads a key's array and replaces it.

   internal TaggregateIndex(TaggregateMemoryImageStateStore store, Func<TTaggregate, IEnumerable<TKey>> keySelector)
   {
      _store = store;
      _keySelector = keySelector;
   }

   public IReadOnlyCollection<ITaggregateReference<TTaggregate>> Lookup(TKey key)
   {
      var unitOfWork = _store.AmbientUnitOfWork;
      using var call = unitOfWork?.Calls.BeginSynchronous();
      _store.EnsureLoaded();
      if(!_committedReferencesByKey.TryGetValue(key, out var committed)) committed = [];
      if(_store.FindSession(unitOfWork) is not {} session || !session.HasHeldInstances<TTaggregate>()) return committed;
      return GetReferencesWithUnitOfWorkChanges(committed, key, session);
   }

   ///<summary>Read your own writes: what the unit of work holds is filed as its copies now are, not as they were committed.<br/>
   /// A method of its own, since its lambdas' closure would otherwise be allocated on every lookup, overlay or not.</summary>
   ITaggregateReference<TTaggregate>[] GetReferencesWithUnitOfWorkChanges(ITaggregateReference<TTaggregate>[] committed, TKey key, MemoryImageStateStoreSession session)
   {
      //performance: Recomputes the keys of every copy the unit of work holds at each lookup, so a lookup costs in proportion
      //   to the copies held: 54 to 58 µs with 1,000. Cache each copy's keys, recomputed only when it publishes (the-taggregate-store.md).
      return [..committed.Where(it => !session.HasHeldTaggregate(it.Id)),
                ..session.GetHeldInstances<TTaggregate>().Where(it => _keySelector(it).Contains(key)).Select(it => _store.Reference<TTaggregate>(it.Id))];
   }

   public IIndexReplacement CreateReplacement(IReadOnlyList<ITaggregate> loaded) => new Replacement(this, loaded);

   ///<summary>The keys each changed taggregate leaves and gains. The index stores no record of a taggregate's keys: those it leaves are<br/>
   /// the keys of its committed instance, which stays the old one until the commit, and which no other unit of work can commit<br/>
   /// meanwhile, since this one holds the taggregate's lock.</summary>
   public IPreparedIndexChange Prepare(IReadOnlyList<(EntityId Id, ITaggregate? NewState)> changedTaggregates)
   {
      var keyChanges = changedTaggregates.Select(it => new IndexKeyChange(it.Id,
                                                                   oldKeys: GetDistinctKeys(_store.Committed.FindInstance(it.Id) as TTaggregate),
                                                                   newKeys: GetDistinctKeys(it.NewState as TTaggregate)))
                                        .Where(it => it.HasOldOrNewKeys)
                                        .ToList();
      keyChanges.ForEach(AssertIndexedUnderOldKeys);
      return new PreparedChange(this, keyChanges);
   }

   ///<summary>The keys <see cref="_keySelector"/> gives <paramref name="taggregate"/>, each once; none for no taggregate.</summary>
   TKey[] GetDistinctKeys(TTaggregate? taggregate) => taggregate == null ? [] : [.._keySelector(taggregate).Distinct()];

   ///<summary>Fails the unit of work, while it can still roll back, if the key function gives the committed instance a key it isn't<br/>
   /// filed under: a key function that reads anything but the taggregate's own state, which the committed index can't follow.</summary>
   void AssertIndexedUnderOldKeys(IndexKeyChange keyChange)
   {
      foreach(var oldKey in keyChange.OldKeys)
         State.Assert(_committedReferencesByKey.TryGetValue(oldKey, out var references) && references.Any(it => it.Id == keyChange.Id),
                      $"The index of {typeof(TTaggregate).FullName} by {typeof(TKey).FullName} gives taggregate {keyChange.Id}'s committed state the key {oldKey}, but doesn't file it there. An index's key function must give keys from the taggregate's own state alone, the same each time.");
   }

   void Apply(IReadOnlyList<IndexKeyChange> keyChanges) => _indexUpdateMonitor.Locked(() =>
   {
      foreach(var keyChange in keyChanges)
      {
         foreach(var removedKey in keyChange.OldKeys.Except(keyChange.NewKeys))
         {
            ITaggregateReference<TTaggregate>[] remaining = [.._committedReferencesByKey[removedKey].Where(it => it.Id != keyChange.Id)];
            if(remaining.Length == 0) _committedReferencesByKey.TryRemove(removedKey, out _);
            else _committedReferencesByKey[removedKey] = remaining;
         }

         foreach(var addedKey in keyChange.NewKeys.Except(keyChange.OldKeys))
            _committedReferencesByKey[addedKey] = [..(_committedReferencesByKey.GetValueOrDefault(addedKey) ?? []), _store.Reference<TTaggregate>(keyChange.Id)];
      }
   });

   ///<summary>How a unit of work's commit refiles one taggregate: from the keys of its committed instance to those of its new state.</summary>
   sealed class IndexKeyChange
   {
      internal IndexKeyChange(EntityId id, TKey[] oldKeys, TKey[] newKeys)
      {
         Id = id;
         OldKeys = oldKeys;
         NewKeys = newKeys;
      }

      internal EntityId Id { get; }
      internal TKey[] OldKeys { get; }
      internal TKey[] NewKeys { get; }

      ///<summary>Whether the taggregate is filed, or to be filed, under any key of this index at all.</summary>
      internal bool HasOldOrNewKeys => OldKeys.Length > 0 || NewKeys.Length > 0;
   }

   sealed class PreparedChange : IPreparedIndexChange
   {
      readonly TaggregateIndex<TTaggregate, TKey> _index;
      readonly IReadOnlyList<IndexKeyChange> _keyChanges;

      internal PreparedChange(TaggregateIndex<TTaggregate, TKey> index, IReadOnlyList<IndexKeyChange> keyChanges)
      {
         _index = index;
         _keyChanges = keyChanges;
      }

      public void Apply() => _index.Apply(_keyChanges);
   }
}
