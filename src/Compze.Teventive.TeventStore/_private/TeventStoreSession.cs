using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Internals.SystemCE.ReactiveCE;
using Compze.Threading.Tasks;
using Compze.Teventive._internal;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates.Tevents;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.TeventStore._private;

///<summary>The tevent store's part of one unit of work: the taggregates it got for update, each built from its history once for the<br/>
/// unit of work, and those it created or added. Each tevent they publish is written to the tevent store as its taggregate hands it out, inside the unit of<br/>
/// work's transaction, and then dispatched. The database commits or rolls back the writes with the transaction, so this session has<br/>
/// nothing to prepare or commit itself. A taggregate that publishes an <see cref="ITaggregateDeletedTevent"/> is deleted: its history,<br/>
/// which ends with that tevent, is kept, and the unit of work no longer finds it.</summary>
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
      var holds = _heldTaggregates.TryGetValue(id, out held);
      if(_deletedTaggregates.Contains(id)) held = null;
      return holds;
   }

   public bool TryGetForUpdate<TTaggregate>(EntityId id, [NotNullWhen(true)] out TTaggregate? taggregate) where TTaggregate : class, ITaggregate
   {
      if(TryGetHeld(id, out var held))
      {
         taggregate = held == null ? null : TaggregateTeventStore.AsRequested<TTaggregate>(held);
         return taggregate != null;
      }

      //Read with the database's update lock, which the transaction holds until it completes.
      taggregate = HoldTheInstanceFrom<TTaggregate>(id, _store.TeventStore.GetTaggregateHistoryForUpdate(id));
      return taggregate != null;
   }

   public async Task<TTaggregate?> TryGetForUpdateAsync<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate
   {
      if(TryGetHeld(id, out var held)) return held == null ? null : TaggregateTeventStore.AsRequested<TTaggregate>(held);

      //Read with the database's update lock, as in TryGetForUpdate, waiting for it holding no thread.
      var history = await _store.TeventStore.GetTaggregateHistoryForUpdateAsync(id, _unitOfWork.Calls).caf();
      return _unitOfWork.Calls.InSynchronousCallback(() => HoldTheInstanceFrom<TTaggregate>(id, history));
   }

   ///<summary>The taggregate <paramref name="id"/> built from <paramref name="history"/>, which this unit of work now holds, or null if the<br/>
   /// history is empty.</summary>
   TTaggregate? HoldTheInstanceFrom<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate
   {
      var taggregate = _store.InstanceFrom<TTaggregate>(history);
      if(taggregate == null) return null;

      Hold(id, taggregate);
      FollowTheTeventStreamOf(taggregate);
      return taggregate;
   }

   public TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      var taggregate = _store.NewInstance<TTaggregate>();
      _createdTaggregates.Add(taggregate);
      ((ITaggregateStoreInternals)taggregate).UnitOfWork = _unitOfWork;
      var isHeld = false;
      _teventStreamSubscriptions.Add(taggregate.TeventStream.Subscribe(tevent =>
      {
         //Held by its id, which its first tevent gave it, before that tevent is written and dispatched, so that a handler that gets it
         //meanwhile gets this instance.
         if(!isHeld) HoldTheCreated(taggregate);
         isHeld = true;
         WriteAndDispatch([WithIdentity(tevent)]);
      }));
      return taggregate;
   }

   void HoldTheCreated(ITaggregate taggregate)
   {
      State.Assert(!_heldTaggregates.ContainsKey(taggregate.Id), () => $"Taggregate {taggregate.Id} is already in this unit of work.");
      _heldTaggregates.Add(taggregate.Id, taggregate);
   }

   public void Add(ITaggregate taggregate)
   {
      State.Assert(taggregate.Version > 0, () => $"{taggregate.GetType().Name} has published no tevent, so it has no id: there is nothing to add.");
      State.Assert(!_heldTaggregates.ContainsKey(taggregate.Id), () => $"Taggregate {taggregate.Id} is already in this unit of work.");
      var tevents = TakeTheUncommittedTeventsOf(taggregate);
      State.Assert(IsFromItsCreationOn(tevents),
                   () => $"{taggregate.GetType().Name} {taggregate.Id} doesn't have the tevents it published from its creation on, so the tevent store can't add it: an earlier add took them, or it was got from a store. "
                       + "A taggregate is added once, as it is created. To change one a store holds, get it for update.");

      //Held before its tevents are written and dispatched, so that a handler that gets it meanwhile gets this instance. A tevent a
      //handler publishes on it meanwhile stays uncommitted, and is written and dispatched after those, in the order published.
      Hold(taggregate.Id, taggregate);
      for(; tevents.Any(); tevents = TakeTheUncommittedTeventsOf(taggregate)) WriteAndDispatch(tevents);
      FollowTheTeventStreamOf(taggregate);

      static bool IsFromItsCreationOn(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> tevents) => tevents.Count > 0 && tevents[0].Tevent.TaggregateVersion == 1;
   }

   ///<summary>Writes and dispatches each tevent <paramref name="taggregate"/> publishes from now on, as it hands it out.</summary>
   void FollowTheTeventStreamOf(ITaggregate taggregate) =>
      _teventStreamSubscriptions.Add(taggregate.TeventStream.Subscribe(tevent => WriteAndDispatch([WithIdentity(tevent)])));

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

   static List<ITaggregateTevent<ITaggregateTeventWithIdentity>> TakeTheUncommittedTeventsOf(ITaggregate taggregate)
   {
      List<ITaggregateTevent<ITaggregateTeventWithIdentity>> taken = [];
      taggregate.Commit(committedTevents => taken = [..committedTevents.Select(WithIdentity)]);
      return taken;
   }

   ///<summary>A tevent a kept taggregate published, as the store keeps it: with the identity its type promises.</summary>
   ///<remarks>The store keeps only classes whose tevents have identity, so the cast can't fail while that holds.</remarks>
   static ITaggregateTevent<ITaggregateTeventWithIdentity> WithIdentity(ITaggregateTevent<ITaggregateTevent> publishedTevent) =>
      publishedTevent as ITaggregateTevent<ITaggregateTeventWithIdentity>
   ?? throw new InvalidOperationException($"{publishedTevent.Tevent.GetType().FullName} has no identity, so a tevent store can't keep it. A taggregate kept in a tevent store publishes tevents implementing {nameof(ITaggregateTeventWithIdentity)}.");

   public void AssertNoPublishHasFailed()
   {
      var failed = _heldTaggregates.Values.Concat(_createdTaggregates).FirstOrDefault(it => ((ITaggregateStoreInternals)it).APublishHasFailed);
      State.Assert(failed == null, () => $"A publish failed on {failed!.GetType().Name} {failed.Id} in this unit of work, so its state can't be trusted. The unit of work rolls back.");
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
