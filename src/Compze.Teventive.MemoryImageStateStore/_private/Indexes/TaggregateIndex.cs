using System.Collections.Concurrent;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Teventive.TaggregateStores;
using Compze.Threading;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Indexes;

///<summary>Builds a replacement index during a load and prepares index changes for a unit of work.<br/>
/// The store runs the consumer's key function during preparation so that a failure can still roll back the unit of work.</summary>
interface ITaggregateIndexMaintenance
{
   ///<summary>Creates a replacement index for the taggregates in <paramref name="loaded"/>.</summary>
   IIndexReplacement CreateReplacement(IReadOnlyList<ITaggregate> loaded);

   IPreparedIndexChange Prepare(IReadOnlyList<(EntityId Id, ITaggregate? NewState)> changedTaggregates);
}

///<summary>Index changes computed during preparation and applied when the unit of work commits.</summary>
interface IPreparedIndexChange
{
   void Apply();
}

sealed partial class TaggregateIndex<TTaggregate, TKey> : ITaggregateIndex<TTaggregate, TKey>, ITaggregateIndexMaintenance
   where TTaggregate : class, ITaggregate where TKey : notnull
{
   readonly TaggregateMemoryImageStateStore _store;
   readonly Func<TTaggregate, IEnumerable<TKey>> _getKeys;

   //Read without a lock: a key's array is replaced whole when a commit changes it, never changed in place, so a lookup outside a
   //unit of work returns it as it is, allocating nothing.
   volatile ConcurrentDictionary<TKey, ITaggregateReference<TTaggregate>[]> _committedReferencesByKey = new(); //Replaced whole when the store loads everything.
   readonly IMonitor _indexUpdateMonitor = IMonitor.New();                                                          //Serializes the commits' changes to the arrays, each of which reads a key's array and replaces it.

   internal TaggregateIndex(TaggregateMemoryImageStateStore store, Func<TTaggregate, IEnumerable<TKey>> getKeys)
   {
      _store = store;
      _getKeys = getKeys;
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

   ///<summary>Uses the unit of work's current copies for lookup so that it sees its own writes.<br/>
   /// A separate method avoids allocating a closure on lookups that only read committed state.</summary>
   ITaggregateReference<TTaggregate>[] GetReferencesWithUnitOfWorkChanges(ITaggregateReference<TTaggregate>[] committed, TKey key, MemoryImageStateStoreSession session)
   {
      //performance: Recomputes the keys of every copy the unit of work holds at each lookup, so a lookup costs in proportion
      //   to the copies held: 54 to 58 µs with 1,000. Cache each copy's keys, recomputed only when it publishes (the-taggregate-store.md).
      return [..committed.Where(it => !session.HasHeldTaggregate(it.Id)),
                ..session.GetHeldInstances<TTaggregate>().Where(it => _getKeys(it).Contains(key)).Select(it => _store.GetReference<TTaggregate>(it.Id))];
   }

   public IIndexReplacement CreateReplacement(IReadOnlyList<ITaggregate> loaded) => new Replacement(this, loaded);

   ///<summary>The old and new keys of each changed taggregate. The index computes the old keys from the committed instance.<br/>
   /// The unit of work holds the taggregate's lock, so another unit of work cannot replace that instance before commit.</summary>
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

   ///<summary>The keys <see cref="_getKeys"/> gives <paramref name="taggregate"/>, each once; none for no taggregate.</summary>
   TKey[] GetDistinctKeys(TTaggregate? taggregate) => taggregate == null ? [] : [.._getKeys(taggregate).Distinct()];

   ///<summary>Fails before commit if the key function returns a key under which the committed instance is missing.<br/>
   /// This can happen when the key function depends on state outside the taggregate.</summary>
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
            _committedReferencesByKey[addedKey] = [..(_committedReferencesByKey.GetValueOrDefault(addedKey) ?? []), _store.GetReference<TTaggregate>(keyChange.Id)];
      }
   });

   ///<summary>The keys of one taggregate before and after a commit.</summary>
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

      ///<summary>Whether the taggregate has any keys before or after the change.</summary>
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
