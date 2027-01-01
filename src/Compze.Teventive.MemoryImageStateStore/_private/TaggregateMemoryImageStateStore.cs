using System.Collections.Concurrent;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive.MemoryImageStateStore._private.Indexes;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates._internal;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Threading;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>The memory image state store: the committed taggregates, as read only instances that any thread reads without a lock, their indexes,<br/>
/// the lock each one is changed under, and the storages that persist committed state. What one unit of work changes is in its<br/>
/// <see cref="MemoryImageStateStoreSession"/>, until the unit of work commits.</summary>
sealed class TaggregateMemoryImageStateStore : ITaggregateStore, IMemoryImageStateStore, IAsyncDisposable
{
   readonly TaggregateUnitsOfWork _unitsOfWork;
   readonly IReadOnlyDictionary<Type, SnapshotableTaggregateClass> _declaredClasses;
   readonly ConcurrentDictionary<EntityId, object> _references = new();
   readonly IMonitor _loadingMonitor = IMonitor.New(); //Taken by every load, and by writing everything anew, so that none installs what it read over what another did.
   readonly UnitOfWorkAndReloadGate _gate = new();
   enum LoadState { NeverLoaded, Loaded, CommitInDoubt }
   volatile LoadState _loadState;
   volatile bool _isDisposed;

   internal TaggregateMemoryImageStateStore(TaggregateUnitsOfWork unitsOfWork,
                                 IEnumerable<SnapshotableTaggregateClass> declaredClasses,
                                 IEnumerable<Func<TaggregateMemoryImageStateStore, ITaggregateIndexMaintenance>> indexes,
                                 IReadOnlyList<ITaggregateStorage> storages,
                                 LoadingThreads loadingThreads)
   {
      _unitsOfWork = unitsOfWork;
      _declaredClasses = declaredClasses.ToDictionary(it => it.Class);
      TaggregateClasses = [.._declaredClasses.Keys];
      Storages = new TaggregateStorages(storages);
      Indexes = [..indexes.Select(createIndex => createIndex(this))];
      Committed = new CommittedTaggregates(Indexes, loadingThreads);
   }

   ///<summary>Rejects every use from now on, then releases each storage, and with it the storage's lock, for the next memory image to take,<br/>
   /// once no write of this one can still land: see <see cref="StorageLock"/>.</summary>
   ///<remarks>A unit of work under way when disposal starts: one that has prepared its write commits or rolls back as it would have, and one<br/>
   /// that hasn't gets, adds and prepares nothing more, so it rolls back.</remarks>
   public ValueTask DisposeAsync()
   {
      _isDisposed = true;
      return Storages.DisposeAsync();
   }

   ///<summary>Rejects use of a store that is disposed: what it holds in memory may no longer be what its storage holds, since another memory<br/>
   /// image may hold the storage by now.</summary>
   void AssertNotDisposed() =>
      State.Assert(!_isDisposed, () => "The memory image state store is disposed, as its container is, so it is used no more: another memory image may hold its storage by now, and what this one holds may no longer be what the storage holds.");

   public string Name => "the memory image state store";

   public IReadOnlyList<Type> TaggregateClasses { get; }

   internal TaggregateStorages Storages { get; }

   internal IReadOnlyList<ITaggregateIndexMaintenance> Indexes { get; }

   internal TaggregateUpdateLocks UpdateLocks { get; } = new();

   internal CommittedTaggregates Committed { get; }

   ///<summary>The index of exactly <typeparamref name="TTaggregate"/> by exactly <typeparamref name="TKey"/>: not one whose interface is<br/>
   /// merely assignable to it, such as an index of a subclass beside one of its base class.</summary>
   internal ITaggregateIndex<TTaggregate, TKey> GetIndex<TTaggregate, TKey>() where TTaggregate : class, ITaggregate where TKey : notnull =>
      Indexes.OfType<TaggregateIndex<TTaggregate, TKey>>().Single();

   ///<summary>Inside a unit of work, the taggregate as it left it: its copy, or none when it deleted it. Otherwise the committed instance.</summary>
   public TaggregateLookup<TTaggregate> Lookup<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate
   {
      var unitOfWork = AmbientUnitOfWork;
      using var call = unitOfWork?.Calls.BeginSynchronous();
      EnsureLoaded();
      //todo: Inside a unit of work, a taggregate it didn't get for update is read committed: what it reads can change under the
      //   unit of work, so a decision made from it isn't protected. Recording the version of each such taggregate read, and checking
      //   them all as the unit of work prepares, would make it correct by construction. Raised by the taggregate store spike's isolation review,
      //   2026-11-16: not designed.
      var found = FindSession(unitOfWork) is {} session && session.TryGetHeld(id, out var held) ? held : Committed.FindInstance(id);
      return TaggregateLookup<TTaggregate>.FromHeldInstance(id, found);
   }

   ///<summary>One reference for each taggregate, made at the first request, so that index lookups allocate none. A request for it as<br/>
   /// a class the first reference can't be cast to gets a new one, which is equal to it.</summary>
   public ITaggregateReference<TTaggregate> GetReference<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate =>
      _references.GetOrAdd(id, static (taggregateId, store) => new TaggregateReference<TTaggregate>(store, taggregateId), this) as ITaggregateReference<TTaggregate>
   ?? new TaggregateReference<TTaggregate>(this, id);

   ///<remarks>Enters the gate, so that a unit of work that starts during a load waits for it there.</remarks>
   public ITaggregateStoreSession NewSession(TaggregateUnitOfWork unitOfWork)
   {
      AssertCanChangeStore();
      EnsureLoaded();
      return new MemoryImageStateStoreSession(this, unitOfWork, _gate);
   }

   public TResult ConsistentRead<TResult>(Func<TResult> read)
   {
      CommittedTaggregates.AssertSynchronousCallback(read);
      using var call = AmbientUnitOfWork?.Calls.BeginSynchronous();
      EnsureLoaded();
      return Committed.ConsistentRead(read);
   }

   internal void AssertCanChangeStore()
   {
      AssertNotDisposed();
      State.Assert(!Committed.IsCurrentThreadInConsistentRead, () => "Only reads are allowed inside ConsistentRead.");
   }

   public StorageChanges LoadFromStorage(Action? beforeLoad = null)
   {
      AssertCanChangeStore();
      State.Assert(!Storages.IsEmpty,
                   () => $"This memory image state store has no storage to reload from: it was composed with {nameof(MemoryImageStateStoreBuilder.HoldInMemoryOnly)}, so it holds its taggregates in memory only, and a reload would remove every one of them.");
      State.Assert(!HasAmbientSession(), () => "A unit of work that has changed taggregates of the memory image state store can't reload it: the reload waits for every such unit of work to complete, this one included.");
      return _gate.RunExclusively(() =>
      {
         beforeLoad?.Invoke();
         return _loadingMonitor.Locked(() =>
         {
            var before = _loadState != LoadState.NeverLoaded ? Committed.Instances : new Dictionary<EntityId, ITaggregate>();
            var stored = Storages.LoadAll();
            var changed = stored.Where(it => before.TryGetValue(it.Id, out var held) && HasChanged(it, held)).Select(it => it.Id).ToList();
            var loadedIds = stored.Select(it => it.Id).ToHashSet();
            Install(stored);
            return new StorageChanges(added: [..loadedIds.Where(id => !before.ContainsKey(id))],
                                           changed: changed,
                                           removed: [..before.Keys.Where(id => !loadedIds.Contains(id))]);
         });
      });
   }

   ///<summary>Whether <paramref name="loaded"/> differs from <paramref name="held"/>, the instance the store held of the taggregate: in<br/>
   /// class, in version, or in state as the storage writes state. A snapshot of <paramref name="held"/> is taken only when the storage<br/>
   /// doesn't know the state unchanged since the store last read or wrote it.</summary>
   bool HasChanged(TaggregateSnapshot loaded, ITaggregate held) =>
      loaded.TaggregateClass != held.GetType()
   || loaded.Version != held.Version
   || (!loaded.IsUnchangedSinceLastReadOrWrite && !Storages.HasSameState(loaded, GetDeclaredClass(held.GetType()).TakeSnapshot(held)));

   public void WriteAllToStorage()
   {
      AssertCanChangeStore();
      State.Assert(!Storages.IsEmpty,
                   () => $"This memory image state store has no storage to write its taggregates to: it was composed with {nameof(MemoryImageStateStoreBuilder.HoldInMemoryOnly)}, so it holds its taggregates in memory only.");
      State.Assert(!HasAmbientSession(), () => "A unit of work that has changed taggregates of the memory image state store can't have it write every taggregate anew: that waits for every such unit of work to complete, this one included.");
      _gate.RunExclusively(() => _loadingMonitor.Locked(() =>
      {
         if(_loadState != LoadState.Loaded) LoadEverything();
         Storages.WriteAll([..Committed.Instances.Select(it => TakeSnapshot(it.Value))]);
      }));
   }

   internal TaggregateSnapshot TakeSnapshot(ITaggregate taggregate) => new(taggregate.GetType(), taggregate.Id, taggregate.Version, GetDeclaredClass(taggregate.GetType()).TakeSnapshot(taggregate));

   ///<summary>Inside a unit of work, as it left them: the instances of the class it holds, and the committed ones it doesn't hold.<br/>
   /// Otherwise the committed ones.</summary>
   public IReadOnlyCollection<ITaggregateReference<TTaggregate>> GetAllReferences<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      var unitOfWork = AmbientUnitOfWork;
      using var call = unitOfWork?.Calls.BeginSynchronous();
      EnsureLoaded();
      //Enumerated, not read through Values, which takes every lock of the dictionary and copies every taggregate of every class.
      var committedIds = Committed.Instances.Where(it => it.Value is TTaggregate).Select(it => it.Key);
      var ids = FindSession(unitOfWork) is {} session
                   ? committedIds.Where(id => !session.HasHeldTaggregate(id)).Concat(session.GetHeldInstances<TTaggregate>().Select(it => it.Id))
                   : committedIds;
      return [..ids.Select(GetReference<TTaggregate>)];
   }

   ///<summary>This store's session in the unit of work of the ambient transaction, if that unit of work has needed the store yet.<br/>
   /// Allocates nothing.</summary>
   internal MemoryImageStateStoreSession? FindSession(TaggregateUnitOfWork? unitOfWork) => (MemoryImageStateStoreSession?)unitOfWork?.FindSession(this);

   internal TaggregateUnitOfWork? AmbientUnitOfWork => Committed.IsCurrentThreadInConsistentRead ? null : _unitsOfWork.FindOrCreateReadUnitOfWork();

   bool HasAmbientSession()
   {
      var unitOfWork = AmbientUnitOfWork;
      using var call = unitOfWork?.Calls.BeginSynchronous();
      return FindSession(unitOfWork) != null;
   }

   internal SnapshotableTaggregateClass GetDeclaredClass(Type taggregateClass)
   {
      State.Assert(_declaredClasses.ContainsKey(taggregateClass),
                   $"The memory image state store persists no {taggregateClass.FullName}: it persists {string.Join(", ", TaggregateClasses.Select(it => it.FullName))}. Declare the class where the store is composed.");
      return _declaredClasses[taggregateClass];
   }

   ITaggregate GetOrRestoreTaggregate(TaggregateSnapshot snapshot) => snapshot.RestoredTaggregate ?? GetDeclaredClass(snapshot.TaggregateClass).Restore(snapshot.Id, snapshot.Version, snapshot.Snapshot);

   ///<summary>Fills the store from its storages, once, at its first use: every read, and every unit of work's first use of the store, starts<br/>
   /// here, so it rejects them all once the store is disposed.</summary>
   internal void EnsureLoaded()
   {
      AssertNotDisposed();
      if(_loadState == LoadState.Loaded) return;
      if(_loadState == LoadState.NeverLoaded)
         _loadingMonitor.Locked(() =>
         {
            if(_loadState == LoadState.NeverLoaded) LoadEverything();
         });
      if(_loadState == LoadState.CommitInDoubt) RecoverOrRejectUse();
   }

   ///<summary>Replaces the committed taggregates, and what the indexes file, with what the storages hold.</summary>
   void LoadEverything() => Install(Storages.LoadAll());

   void RecoverOrRejectUse()
   {
      if(!Committed.IsCurrentThreadInConsistentRead) _gate.TryRecover(ReloadIfStillInDoubt);
      AssertNoCommitInDoubt();

      void ReloadIfStillInDoubt()
      {
         if(_loadState == LoadState.CommitInDoubt) _loadingMonitor.Locked(LoadEverything);
      }
   }

   ///<summary>Called before the taggregate locks are released. Concurrent uncertain commits to the same tables need just one<br/>
   /// wait for all their writes and one reload, once every open unit of work has ended.</summary>
   internal void MarkCommitInDoubt() => _loadState = LoadState.CommitInDoubt;

   internal void AssertNoCommitInDoubt() =>
      State.Assert(_loadState != LoadState.CommitInDoubt, () => "A commit to the memory image state store's tables is in doubt. Once open units of work finish, the next use reloads the committed rows and indexes.");

   ///<summary>Replaces the committed taggregates, and what the indexes file, with the taggregates of <paramref name="stored"/>, what<br/>
   /// the storages have just loaded. Called under <see cref="_loadingMonitor"/>.</summary>
   void Install(IReadOnlyList<TaggregateSnapshot> stored)
   {
      Committed.ReplaceWith([..stored.Select(GetOrRestoreTaggregate)]);
      _loadState = LoadState.Loaded;
   }
}
