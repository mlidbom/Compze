using System.Transactions;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.SystemBX.ReactiveBX;
using Compze.Threading.Tasks;
using Compze.Internals.TransactionsBX;
using Compze.Teventive._internal;
using Compze.Teventive.MemoryImageStateStore._private.Indexes;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates.Tevents;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>The memory image state store's part of one unit of work: the private copies of the taggregates it got for update, the new ones it<br/>
/// created or added, and the locks of all of them. The tevents the copies publish go to the unit of work, which dispatches them as each<br/>
/// publish cascade ends, inside the transaction. A copy that publishes an <see cref="ITaggregateDeletedTevent"/> is deleted: the<br/>
/// unit of work no longer finds it, and the commit takes it out of the store. When the transaction prepares, this session prepares the storage's<br/>
/// write and the indexes' changes, and at the commit it makes the copies the committed instances.</summary>
sealed class MemoryImageStateStoreSession : ITaggregateStoreSession
{
   readonly TaggregateMemoryImageStateStore _store;
   readonly TaggregateUnitOfWork _unitOfWork;
   readonly Dictionary<EntityId, HeldTaggregate> _heldTaggregates = new();

   ///<summary>The taggregates this unit of work created, each held by its id from the tevent that creates it on.</summary>
   readonly List<ITaggregate> _createdTaggregates = [];
   readonly HashSet<Type> _heldClasses = [];
   readonly HashSet<EntityId> _idsLockedForUpdate = [];
   readonly List<IDisposable> _teventStreamSubscriptions = [];
   readonly CancellationToken _transactionEnded;
   IPreparedWrite? _preparedWrite;
   IReadOnlyList<IPreparedIndexChange> _preparedIndexChanges = [];

   ///<summary>The session of <paramref name="unitOfWork"/> in <paramref name="store"/>. Its transaction's completion ends every wait<br/>
   /// and releases every lock the session took.</summary>
   internal MemoryImageStateStoreSession(TaggregateMemoryImageStateStore store, TaggregateUnitOfWork unitOfWork, UnitOfWorkAndReloadGate gate)
   {
      _store = store;
      _unitOfWork = unitOfWork;
      var completed = new CancellationTokenSource();
      _transactionEnded = completed.Token;
      Transaction.Current._assert().NotNull().OnCompleted(completed.Cancel);
      gate.EnterUnitOfWork(_transactionEnded);
   }

   ///<summary>Whether this unit of work holds a copy of any <typeparamref name="TTaggregate"/>, deleted or not. Allocates nothing.</summary>
   internal bool HasHeldInstances<TTaggregate>()
   {
      foreach(var heldClass in _heldClasses)
         if(heldClass.IsAssignableTo(typeof(TTaggregate))) return true;
      return false;
   }

   internal bool HasHeldTaggregate(EntityId id) => _heldTaggregates.ContainsKey(id);

   ///<summary>Whether this unit of work holds the taggregate <paramref name="id"/>, and if so its copy, or null when the copy is deleted.</summary>
   internal bool TryGetHeld(EntityId id, out ITaggregate? held)
   {
      var isHeld = _heldTaggregates.TryGetValue(id, out var heldTaggregate);
      held = isHeld && !heldTaggregate!.IsDeleted ? heldTaggregate.Taggregate : null;
      return isHeld;
   }

   ///<summary>The copies and new taggregates of <typeparamref name="TTaggregate"/> this unit of work holds, deleted ones not included.</summary>
   internal IEnumerable<TTaggregate> GetHeldInstances<TTaggregate>() where TTaggregate : class, ITaggregate =>
      _heldTaggregates.Values.Where(it => !it.IsDeleted).Select(it => it.Taggregate).OfType<TTaggregate>();

   public TaggregateLookup<TTaggregate> LookupForUpdate<TTaggregate>(EntityId id, CancellationToken cancellationToken) where TTaggregate : class, ITaggregate
   {
      _store.AssertCanChangeStore();
      _store.AssertNoCommitInDoubt();
      if(_heldTaggregates.TryGetValue(id, out var held)) return held.GetLookupResult<TTaggregate>();

      HoldUpdateLock(id, cancellationToken); //Held also when the store holds no such taggregate, so no other unit of work adds one before this one completes.
      return HoldCommittedCopy<TTaggregate>(id);
   }

   public async Task<TaggregateLookup<TTaggregate>> LookupForUpdateAsync<TTaggregate>(EntityId id, CancellationToken cancellationToken) where TTaggregate : class, ITaggregate
   {
      _store.AssertCanChangeStore();
      _store.AssertNoCommitInDoubt();
      if(_heldTaggregates.TryGetValue(id, out var held)) return held.GetLookupResult<TTaggregate>();

      await HoldUpdateLockAsync(id, cancellationToken).caf(); //Held also when the store holds no such taggregate, as in LookupForUpdate.
      return _unitOfWork.Calls.InSynchronousCallback(() => HoldCommittedCopy<TTaggregate>(id));
   }

   ///<summary>A copy of the committed taggregate <paramref name="id"/>, which this unit of work now holds, if the store holds it as a<br/>
   /// <typeparamref name="TTaggregate"/>. One the store holds as another class is not copied. This unit of work holds its update lock<br/>
   /// already.</summary>
   TaggregateLookup<TTaggregate> HoldCommittedCopy<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate
   {
      var committed = _store.Committed.FindInstance(id);
      if(committed is not TTaggregate) return TaggregateLookup<TTaggregate>.FromHeldInstance(id, committed);

      var copy = (TTaggregate)_store.GetDeclaredClass(committed.GetType()).CreateCopy(committed);
      Hold(new HeldTaggregate(copy, isNew: false));
      return TaggregateLookup<TTaggregate>.Found(id, copy);
   }

   public TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      _store.AssertCanChangeStore();
      _store.AssertNoCommitInDoubt();
      var taggregate = (TTaggregate)_store.GetDeclaredClass(typeof(TTaggregate)).CreateInstance();
      _createdTaggregates.Add(taggregate);
      ((ITaggregateStoreInternals)taggregate).UnitOfWork = _unitOfWork;
      HeldTaggregate? held = null;
      //Held by its id, which its first tevent gave it, before that tevent is dispatched, so that a handler that gets it meanwhile gets
      //this instance.
      _teventStreamSubscriptions.Add(taggregate.TeventStream.Subscribe(tevent => Dispatch(tevent, publisher: held ??= HoldNewTaggregate(taggregate))));
      return taggregate;
   }

   ///<summary>Holds <paramref name="taggregate"/>, created in this unit of work, by the id its first tevent gave it, with its lock.</summary>
   HeldTaggregate HoldNewTaggregate(ITaggregate taggregate)
   {
      State.Assert(!_heldTaggregates.ContainsKey(taggregate.Id), $"Taggregate {taggregate.Id} is already in this unit of work.");
      HoldUpdateLock(taggregate.Id, CancellationToken.None);
      State.Assert(_store.Committed.FindInstance(taggregate.Id) == null, $"The memory image state store already holds a taggregate {taggregate.Id}.");
      var held = new HeldTaggregate(taggregate, isNew: true);
      Hold(held, subscribeToTeventStream: false);
      return held;
   }

   void Hold(HeldTaggregate held, bool subscribeToTeventStream = true)
   {
      _heldTaggregates.Add(held.Taggregate.Id, held);
      ((ITaggregateStoreInternals)held.Taggregate).UnitOfWork = _unitOfWork;
      _heldClasses.Add(held.Taggregate.GetType());
      if(subscribeToTeventStream) SubscribeToTeventStream(held);
   }

   ///<summary>Subscribes to the tevent stream of <paramref name="held"/> and dispatches each published tevent.</summary>
   void SubscribeToTeventStream(HeldTaggregate held) =>
      _teventStreamSubscriptions.Add(held.Taggregate.TeventStream.Subscribe(tevent => Dispatch(tevent, publisher: held)));

   void Dispatch(ITaggregateTevent<ITaggregateTevent> tevent, HeldTaggregate publisher)
   {
      publisher.RecordPublishedTevent(tevent);
      _unitOfWork.Dispatch(tevent);
   }

   ///<summary>Takes the lock of the taggregate <paramref name="id"/>, unless this unit of work holds it already, as it does after trying<br/>
   /// to get for update a taggregate the store doesn't hold: a lock can't be taken twice, even by its holder.</summary>
   void HoldUpdateLock(EntityId id, CancellationToken cancellationToken)
   {
      if(_idsLockedForUpdate.Contains(id)) return;
      _store.UpdateLocks.Take(id, _transactionEnded, cancellationToken);
      _idsLockedForUpdate.Add(id);
      _store.AssertNoCommitInDoubt();
   }

   ///<summary>As <see cref="HoldUpdateLock"/>, without blocking a thread while another unit of work holds the lock.</summary>
   async Task HoldUpdateLockAsync(EntityId id, CancellationToken cancellationToken)
   {
      if(_idsLockedForUpdate.Contains(id)) return;
      await _store.UpdateLocks.TakeAsync(id, _transactionEnded, cancellationToken).caf();
      _idsLockedForUpdate.Add(id);
      _store.AssertNoCommitInDoubt();
   }

   public void AssertNoPublicationFailures()
   {
      var failed = _heldTaggregates.Values.Select(it => it.Taggregate).Concat(_createdTaggregates).FirstOrDefault(it => ((ITaggregateStoreInternals)it).HasPublicationFailure);
      State.Assert(failed == null, $"A publish failed on {failed!.GetType().Name} {failed.Id} in this unit of work, so its state can't be trusted. The unit of work rolls back.");
   }

   ///<summary>Prepares the storage's write and the indexes' changes, unless <see cref="PrepareAsync"/> did.</summary>
   public void Prepare()
   {
      if(HasPrepared) return;
      var changed = GetChangedTaggregates();
      _preparedWrite = _store.Storage.Prepare(GetSnapshotsToSave(changed), GetIdsToDelete(changed));
      PrepareIndexChanges(changed);
   }

   ///<summary>Prepares the storage's write and the indexes' changes, if the storage writes in the unit of work's transaction: see<br/>
   /// <see cref="ITransactionalTaggregateStorage"/>. Otherwise <see cref="Prepare"/> does, as the transaction prepares.</summary>
   public async Task PrepareAsync()
   {
      if(_store.Storage is not ITransactionalTaggregateStorage storage) return;
      var changed = GetChangedTaggregates();
      _preparedWrite = await storage.PrepareAsync(GetSnapshotsToSave(changed), GetIdsToDelete(changed)).caf();
      PrepareIndexChanges(changed);
   }

   bool HasPrepared => _preparedWrite != null;

   ///<summary>The taggregates whose changes the unit of work commits, once the store has asserted that no commit of it is in doubt.</summary>
   IReadOnlyList<HeldTaggregate> GetChangedTaggregates()
   {
      _store.AssertNoCommitInDoubt();
      return [.._heldTaggregates.Values.Where(it => it.IsChanged)];
   }

   IReadOnlyList<TaggregateSnapshot> GetSnapshotsToSave(IReadOnlyList<HeldTaggregate> changed) => [..changed.Where(it => !it.IsDeleted).Select(TakeSnapshot)];

   static IReadOnlyList<EntityId> GetIdsToDelete(IReadOnlyList<HeldTaggregate> changed) => [..changed.Where(it => it is { IsDeleted: true, IsNew: false }).Select(it => it.Taggregate.Id)];

   TaggregateSnapshot TakeSnapshot(HeldTaggregate held) =>
      new(held.Taggregate.GetType(), held.Taggregate.Id, _store.GetDeclaredClass(held.Taggregate.GetType()).TakeSnapshot(held.Taggregate));

   void PrepareIndexChanges(IReadOnlyList<HeldTaggregate> changed)
   {
      var changedStates = changed.Select(it => (it.Taggregate.Id, NewState: it.IsDeleted ? null : it.Taggregate)).ToList();
      _preparedIndexChanges = [.._store.Indexes.Select(index => index.Prepare(changedStates))];
   }

   ///<remarks>Called once the transaction has committed: every database in it has committed, as the transaction's decision, before<br/>
   /// any participant is notified of the outcome. So the copies become the committed instances only once the storage holds them.</remarks>
   public void Commit()
   {
      var write = _preparedWrite._assert().NotNull();
      write.Commit();
      var changed = _heldTaggregates.Values.Where(it => it is { IsChanged: true, IsNewAndDeleted: false }).ToList();
      _store.Committed.InstallCommit([..changed.Select(it => (it.Taggregate.Id, NewState: it.IsDeleted ? null : it.Taggregate))], _preparedIndexChanges);
   }

   public void Rollback() => _preparedWrite?.Discard(); //The copies and the new taggregates are simply never committed.

   public void InDoubt() => _preparedWrite?.InDoubt(_store);

   public void Complete()
   {
      _preparedWrite?.Complete();
      _teventStreamSubscriptions.ForEach(it => it.Dispose());
      foreach(var held in _heldTaggregates.Values.Select(it => it.Taggregate).Concat(_createdTaggregates)) ((ITaggregateStoreInternals)held).UnitOfWork = null;
   }

   ///<summary>A taggregate this unit of work holds: a copy got for update, or a new one added.</summary>
   sealed class HeldTaggregate
   {
      internal HeldTaggregate(ITaggregate taggregate, bool isNew)
      {
         Taggregate = taggregate;
         IsNew = isNew;
      }

      internal ITaggregate Taggregate { get; }
      internal bool IsNew { get; }

      ///<summary>Whether the taggregate has published an <see cref="ITaggregateDeletedTevent"/>, so that the commit takes it out of the store.</summary>
      internal bool IsDeleted { get; private set; }

      bool _hasPublishedTevents;

      ///<summary>Records that the taggregate has published <paramref name="tevent"/>.</summary>
      internal void RecordPublishedTevent(ITaggregateTevent<ITaggregateTevent> tevent)
      {
         _hasPublishedTevents = true;
         if(tevent.Tevent is ITaggregateDeletedTevent) IsDeleted = true;
      }

      ///<summary>Whether committing this unit of work changes the store's taggregate. A copy that published nothing changes nothing,<br/>
      /// and the committed instance stays.</summary>
      internal bool IsChanged => IsNew || _hasPublishedTevents;

      ///<summary>Whether this unit of work both added the taggregate and deleted it, so that it was never stored, and its commit stores nothing of it.</summary>
      internal bool IsNewAndDeleted => IsNew && IsDeleted;

      ///<summary>What a lookup of the taggregate as a <typeparamref name="TTaggregate"/> finds in this unit of work: none once it is deleted.</summary>
      internal TaggregateLookup<TTaggregate> GetLookupResult<TTaggregate>() where TTaggregate : class, ITaggregate =>
         TaggregateLookup<TTaggregate>.FromHeldInstance(Taggregate.Id, IsDeleted ? null : Taggregate);
   }
}
