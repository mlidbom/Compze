using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.SystemBX.ReactiveBX;
using Compze.Threading.Tasks;
using Compze.Teventive._internal;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates.Tevents;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.TeventStore._private;

///<summary>The tevent store's part of one unit of work: the taggregates it got for update, each built from its history once for the<br/>
/// unit of work, and those it created or added. Each tevent they publish is written to the tevent store at publication, inside the unit of<br/>
/// work's transaction, and then dispatched. The database commits or rolls back the writes with the transaction, so this session has<br/>
/// nothing to prepare or commit itself. A taggregate that publishes an <see cref="ITaggregateDeletedTevent"/> is deleted: its history,<br/>
/// which ends with that tevent, is retained, and the unit of work no longer finds it.</summary>
sealed class TeventStoreSession : ITaggregateStoreSession
{
   readonly TaggregateTeventStore _store;
   readonly TaggregateUnitOfWork _unitOfWork;
   readonly Dictionary<EntityId, ITaggregate> _heldTaggregates = new();

   ///<summary>The taggregates this unit of work created, each held by its id from the tevent that creates it on.</summary>
   readonly List<ITaggregate> _createdTaggregates = [];
   readonly HashSet<EntityId> _deletedTaggregates = [];
   readonly List<IDisposable> _teventStreamSubscriptions = [];

   internal TeventStoreSession(TaggregateTeventStore store, TaggregateUnitOfWork unitOfWork)
   {
      _store = store;
      _unitOfWork = unitOfWork;
   }

   ///<summary>Whether this unit of work holds the taggregate <paramref name="id"/>, and if so its instance, or null when it is deleted.</summary>
   internal bool TryGetHeld(EntityId id, out ITaggregate? held)
   {
      var isHeld = _heldTaggregates.TryGetValue(id, out held);
      if(_deletedTaggregates.Contains(id)) held = null;
      return isHeld;
   }

   public TaggregateLookup<TTaggregate> LookupForUpdate<TTaggregate>(EntityId id, CancellationToken cancellationToken) where TTaggregate : class, ITaggregate
   {
      if(TryGetHeld(id, out var held)) return TaggregateLookup<TTaggregate>.FromHeldInstance(id, held);

      //Read with the database's update lock, which the transaction holds until it completes.
      return RestoreAndHoldInstance<TTaggregate>(id, _store.TeventStore.GetTaggregateHistoryForUpdate(id, cancellationToken));
   }

   public async Task<TaggregateLookup<TTaggregate>> LookupForUpdateAsync<TTaggregate>(EntityId id, CancellationToken cancellationToken) where TTaggregate : class, ITaggregate
   {
      if(TryGetHeld(id, out var held)) return TaggregateLookup<TTaggregate>.FromHeldInstance(id, held);

      //Read with the database's update lock, as in LookupForUpdate, without blocking a thread while waiting for it.
      var history = await _store.TeventStore.GetTaggregateHistoryForUpdateAsync(id, _unitOfWork.Calls, cancellationToken).caf();
      return _unitOfWork.Calls.InSynchronousCallback(() => RestoreAndHoldInstance<TTaggregate>(id, history));
   }

   ///<summary>The taggregate <paramref name="id"/> built from <paramref name="history"/>, which this unit of work now holds, if the<br/>
   /// history is that of a <typeparamref name="TTaggregate"/>, not empty and not ended by a deletion.</summary>
   TaggregateLookup<TTaggregate> RestoreAndHoldInstance<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate
   {
      var lookup = _store.RestoreInstance<TTaggregate>(id, history);
      if(lookup.TaggregateOrNull is {} taggregate)
      {
         Hold(id, taggregate);
         SubscribeToTeventStream(taggregate);
      }

      return lookup;
   }

   public TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      var taggregate = _store.CreateInstance<TTaggregate>();
      _createdTaggregates.Add(taggregate);
      ((ITaggregateStoreInternals)taggregate).UnitOfWork = _unitOfWork;
      var isHeld = false;
      _teventStreamSubscriptions.Add(taggregate.TeventStream.Subscribe(tevent =>
      {
         //Held by its id, which its first tevent gave it, before that tevent is written and dispatched, so that a handler that gets it
         //meanwhile gets this instance.
         if(!isHeld) HoldCreatedTaggregate(taggregate);
         isHeld = true;
         WriteAndDispatch([RequireTeventIdentity(tevent)]);
      }));
      return taggregate;
   }

   void HoldCreatedTaggregate(ITaggregate taggregate)
   {
      State.Assert(!_heldTaggregates.ContainsKey(taggregate.Id), $"Taggregate {taggregate.Id} is already in this unit of work.");
      _heldTaggregates.Add(taggregate.Id, taggregate);
   }

   ///<summary>Writes and dispatches each tevent <paramref name="taggregate"/> publishes after subscription.</summary>
   void SubscribeToTeventStream(ITaggregate taggregate) =>
      _teventStreamSubscriptions.Add(taggregate.TeventStream.Subscribe(tevent => WriteAndDispatch([RequireTeventIdentity(tevent)])));

   void Hold(EntityId id, ITaggregate taggregate)
   {
      _heldTaggregates.Add(id, taggregate);
      ((ITaggregateStoreInternals)taggregate).UnitOfWork = _unitOfWork;
   }

   void WriteAndDispatch(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> tevents)
   {
      _store.TeventStore.SaveSingleTaggregateTevents(tevents);
      foreach(var tevent in tevents)
      {
         if(tevent.Tevent is ITaggregateDeletedTevent) _deletedTaggregates.Add(tevent.Tevent.TaggregateId);
         _unitOfWork.Dispatch(tevent);
      }
   }

   ///<summary>A published tevent with the identity required for persistence.</summary>
   ///<remarks>The store persists only classes whose tevents have identity, so the cast can't fail while that holds.</remarks>
   static ITaggregateTevent<ITaggregateTeventWithIdentity> RequireTeventIdentity(ITaggregateTevent<ITaggregateTevent> publishedTevent) =>
      publishedTevent as ITaggregateTevent<ITaggregateTeventWithIdentity>
   ?? throw new InvalidOperationException($"{publishedTevent.Tevent.GetType().FullName} has no identity, so a tevent store can't store it. A taggregate persisted in a tevent store publishes tevents implementing {nameof(ITaggregateTeventWithIdentity)}.");

   public void AssertNoPublicationFailures()
   {
      var failed = _heldTaggregates.Values.Concat(_createdTaggregates).FirstOrDefault(it => ((ITaggregateStoreInternals)it).HasPublicationFailure);
      State.Assert(failed == null, $"A publish failed on {failed!.GetType().Name} {failed.Id} in this unit of work, so its state can't be trusted. The unit of work rolls back.");
   }

   public void Prepare() {} //Each tevent was written as it was published, inside the transaction.

   public void Commit() {} //The database commits the writes with the transaction.

   public void Rollback() {} //The database rolls the writes back with the transaction.

   public void Complete()
   {
      _teventStreamSubscriptions.ForEach(it => it.Dispose());
      foreach(var held in _heldTaggregates.Values.Concat(_createdTaggregates)) ((ITaggregateStoreInternals)held).UnitOfWork = null;
   }
}
