using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.SystemBX.ReactiveBX;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive._internal;
using Compze.Teventive._private.Implementation;
using Compze.Teventive.Taggregates.BaseClasses._private;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates.Tevents._internal;

namespace Compze.Teventive.Taggregates.BaseClasses;

public abstract partial class Taggregate<TTaggregate, TTaggregateTevent, TTaggregateTeventImplementation, TWrapperTeventInterface, TWrapperTeventImplementation> :
   TeventApplyingRoot<TTaggregate, TTaggregateTevent>,
   ITaggregate<TTaggregateTevent>,
   ITeventiveInternals<TTaggregateTevent, TTaggregateTeventImplementation>,
   ITaggregateStoreInternals,
   ITaggregateRestoreState
   where TWrapperTeventImplementation : TWrapperTeventInterface
   where TWrapperTeventInterface : ITaggregateTevent<TTaggregateTevent>
   where TTaggregate : Taggregate<TTaggregate, TTaggregateTevent, TTaggregateTeventImplementation, TWrapperTeventInterface, TWrapperTeventImplementation>
   where TTaggregateTevent : class, ITaggregateTevent
   where TTaggregateTeventImplementation : TaggregateTevent, TTaggregateTevent
{
   static Taggregate() => TaggregateTypeValidator<TTaggregate, TTaggregateTeventImplementation, TTaggregateTevent>.AssertValidStaticStructure();

   ///<summary>Only <typeparamref name="TTaggregate"/> constructs its base class, passing on the <paramref name="dependencies"/> Compze passes to it.</summary>
   protected Taggregate(TaggregateDependencies dependencies)
   {
      Argument.NotNull(dependencies);
      _dependencies = dependencies;
      // ReSharper disable once VirtualMemberCallInConstructor The routing is a table in a static field, and the assertion that the class declares its own must run at construction.
      TeventHandlers?.AssertMatchingDeclaringType(this);
   }

   readonly TaggregateDependencies _dependencies;

   protected virtual Type WrapperTeventImplementation => typeof(TWrapperTeventImplementation);

   TWrapperTeventInterface WrapTevent(TTaggregateTevent tevent) =>
      (TWrapperTeventInterface)TaggregateIdentifyingTevent.WrapIn(WrapperTeventImplementation, tevent);

   ///<summary>The routing of this taggregate's class to its tevent handlers, when the class declares one: the table the class declares with<br/>
   /// <see cref="DeclareHandlers"/>, or a subclass with <see cref="TeventRouting{TInstance,TTevent}.Extend{TSubclass}"/>, stores in a static field, and<br/>
   /// returns from its override: <c>protected override TeventRouting TeventHandlers => Handlers;</c> None unless overridden. A class that<br/>
   /// inherits its base class's is rejected when it is constructed: every class with tevent handlers overrides it with its own.</summary>
   protected virtual TeventRouting? TeventHandlers => null;

   ///<summary>Declares the tevent handlers of <typeparamref name="TTaggregate"/>, for it to store in a static field and return from its override of<br/>
   /// <see cref="TeventHandlers"/>. They run after every applier has applied the tevent, and a tevent may reach none.<br/>
   /// A tevent reaches every handler it matches, one after another, in the order <paramref name="declare"/> declares them.<br/>
   /// A subclass of <typeparamref name="TTaggregate"/> extends that routing with <see cref="TeventRouting{TInstance,TTevent}.Extend{TSubclass}"/>, whose handlers come after these.</summary>
   protected static TeventRouting<TTaggregate, TTaggregateTevent> DeclareHandlers(Action<TeventRouting<TTaggregate, TTaggregateTevent>.Declaration> declare) =>
      TeventRouting<TTaggregate, TTaggregateTevent>.DeclareHandlers(declare);

   int _reentrancyLevel;
   bool _applyingTevents;
   bool _isReadOnly;
   TaggregateUnitOfWork? _unitOfWork;

   ///<summary>Whether this instance is being restored from a snapshot: from <see cref="RestoreIdentity"/> until the store that restores it<br/>
   /// has its restoring code return, or else until its first publish.</summary>
   bool _isBeingRestored;
   bool _hasPublicationFailure;

   ///<summary>Whether this taggregate has published, or been loaded with, a tevent that deletes it, an <see cref="ITaggregateDeletedTevent"/>.</summary>
   bool _isDeleted;

   ///<summary>The tevents of publish cascades that have ended, yet to be delivered to the observers of <see cref="ITaggregate.TeventStream"/>,<br/>
   /// in the order published.</summary>
   readonly Queue<TWrapperTeventInterface> _pendingTevents = new();

   ///<summary>Whether tevents are being delivered to the observers of <see cref="ITaggregate.TeventStream"/>, so that a publish an observer<br/>
   /// makes meanwhile, on this taggregate, has its tevents delivered after those before them, not from inside the observer.</summary>
   bool _isDeliveringTevents;

   ///<summary>The limit on additional tevents handlers may publish on this taggregate during delivery. Without a limit, handlers<br/>
   /// that trigger each other could publish indefinitely.</summary>
   const int MaximumAdditionalTeventsPerDelivery = 100;

   ///<summary>Throws unless this instance may be changed. A committed instance, which a taggregate store serves to readers, is read<br/>
   /// only: it is changed by getting it for update, inside a unit of work.</summary>
   void AssertMutable() =>
      State.Assert(!_isReadOnly, $"{GetType().Name} {Id} is an instance a taggregate store serves to readers, which is read only. Get it for update from an ITaggregateStoreUpdater, inside a unit of work, to change it.");

   protected TTevent Publish<TTevent>(TTevent tevent) where TTevent : TTaggregateTeventImplementation
   {
      var unitOfWork = _unitOfWork;
      using var publishing = unitOfWork?.Calls.BeginSynchronous();
      unitOfWork?.AssertPreparationNotStarted();
      AssertMutable();
      try
      {
         return PublishCore(tevent);
      }
      catch
      {
         _hasPublicationFailure = true;
         throw;
      }
   }

   ///<summary>Gives a new, empty instance, being restored from a snapshot of a taggregate's state, the taggregate's id. The<br/>
   /// restoring code calls it first, before it sets any other state. A restored taggregate exists, so its version is at least 1.<br/>
   /// From then until the restore is over, its entity collections take restored entities, through <c>AddWhileRestoring</c>. A restore by a<br/>
   /// taggregate store is over when the restoring code returns; any other, at the instance's first publish.</summary>
   protected void RestoreIdentity(EntityId id)
   {
      State.Assert(Version == 0, $"{nameof(RestoreIdentity)} restores a new, empty instance, and this {GetType().Name} has version {Version}.");
#pragma warning disable CS0618 // Type or member is obsolete
      base.Id = id;
#pragma warning restore CS0618 // Type or member is obsolete
      Version = 1;
      _isBeingRestored = true;
   }

   TTevent PublishCore<TTevent>(TTevent tevent) where TTevent : TTaggregateTeventImplementation
   {
      State.Assert(!_applyingTevents, () => "You cannot raise tevents from within tevent appliers");
      _isBeingRestored = false;
      State.Assert(!_isDeleted, $"{GetType().Name} {Id} is deleted: it has published an {nameof(ITaggregateDeletedTevent)}, so it can publish nothing more, such as {tevent.GetType().FullName}.");

      var wrapped = WrapTevent(tevent);

      //performance: Each publish allocates two delegates here, two in Apply and two in DeliverPendingTevents, for ScopedChange.Enter. A
      //   publish allocated 784 bytes in a Debug build on 2026-12-11. The delegates' share wasn't measured.
      using(ScopedChange.Enter(() => _reentrancyLevel++, () => _reentrancyLevel--))
      {
         ((IMutableTaggregateTevent)tevent).SetTaggregateVersionInternal(Version + 1);
         ((IMutableTaggregateTevent)tevent).SetUtcTimeStampInternal(UtcNow);
         if(Version == 0)
         {
            if(tevent is not ITaggregateCreatedTevent) throw new Exception($"The first published tevent {tevent.GetType()} did not implement {nameof(ITaggregateCreatedTevent)}. The first tevent an taggregate publishes must always implement {nameof(ITaggregateCreatedTevent)}.");
            if(tevent.TaggregateId is null)
               throw new Exception($"{nameof(ITaggregateTevent.TaggregateId)} was null in {nameof(ITaggregateCreatedTevent)}");
            ((IMutableTaggregateTevent)tevent).SetTaggregateVersionInternal(1);
         } else
         {
            if(tevent.TaggregateId is not null && tevent.TaggregateId != Id) throw new ArgumentOutOfRangeException($"Tried to raise tevent for Taggregated: {tevent.TaggregateId} from Taggregate with Id: {Id}.");
            ((IMutableTaggregateTevent)tevent).SetTaggregateIdInternal(Id);
         }
         Apply(wrapped);
         _pendingTevents.Enqueue(wrapped);
         TeventHandlers?.Dispatch(this, wrapped);
      }

      if(_reentrancyLevel == 0)
      {
         AssertInvariants(); //It is allowed to enter a temporarily invalid state that will be corrected by new tevents published by tevent handlers. So we only check invariants once this tevent has been fully published including tevents published by handlers of the original tevent.
         DeliverPendingTevents();
      }

      return tevent;
   }

   ///<summary>The time now, by the clock of the container that built this taggregate, cut to whole microseconds as the stamps of its<br/>
   /// tevents are: a tevent published now has this very time as its <see cref="ITaggregateTevent.UtcTimeStamp"/>. For a time of the<br/>
   /// taggregate's own that a tevent records, such as when what it grants expires.</summary>
   ///<remarks>Whole microseconds are the precision of every database a tevent store persists tevents in, so a time read here, and<br/>
   /// recorded, is the time the store gives back. A test that registers a fake <see cref="TimeProvider"/> in the container moves it.</remarks>
   protected DateTimeOffset UtcNow
   {
      get
      {
         //review-naming: UtcNow, as DateTimeOffset.UtcNow, which it stands in for in a taggregate. Proposed by compze-owner-rep, and
         //   approved by Magnus, on topic 12619393507348299455b158a4c712a1.
         return new DateTimeOffset(_dependencies.Clock.GetUtcNow().UtcDateTime.TruncateToMicroseconds());
      }
   }

   ///<summary>Delivers the tevents of the ended publish cascades to the observers of <see cref="ITaggregate.TeventStream"/>, one at a time, in<br/>
   /// the order published, until none is left. Called by a publish that an observer makes on this taggregate, it returns at once: the<br/>
   /// delivery under way delivers that publish's tevents after those before them.</summary>
   ///<remarks>When an observer throws, the tevents not yet delivered stay queued, and go out before the next publish's.</remarks>
   void DeliverPendingTevents()
   {
      if(_isDeliveringTevents) return;

      var deliveryLimit = _pendingTevents.Count + MaximumAdditionalTeventsPerDelivery;
      using(ScopedChange.Enter(() => _isDeliveringTevents = true, () => _isDeliveringTevents = false))
         for(var deliveryNumber = 1; _pendingTevents.TryDequeue(out var next); deliveryNumber++)
         {
            State.Assert(deliveryNumber <= deliveryLimit,
                         $"While {GetType().Name} {Id} delivered its tevents, the handlers they reached published {MaximumAdditionalTeventsPerDelivery} more on it, so handlers seem to cause each other's tevents without end. The last: {next.Tevent.GetType().FullName}.");
            _teventStream.OnNext(next);
         }
   }

   ///<summary>Applies <paramref name="wrapped"/>, as any root does, rejecting a publish from inside an applier, and noting a deletion.</summary>
   private protected override void Apply(IPublisherTevent<TTaggregateTevent> wrapped)
   {
      using(ScopedChange.Enter(() => _applyingTevents = true, () => _applyingTevents = false))
      {
         if(wrapped.Tevent is ITaggregateDeletedTevent) _isDeleted = true;
         base.Apply(wrapped);
      }
   }

   private protected override void AssertInvariants()
   {
      Invariant.Assert(Id != null, Id.Value != Guid.Empty);
      base.AssertInvariants();
   }

   readonly SimpleObservable<ITaggregateTevent<TTaggregateTevent>> _teventStream = new();
#pragma warning disable CA1033 //These method should NOT clutter the public interface of Taggregates.
   void ITeventiveInternals<TTaggregateTevent, TTaggregateTeventImplementation>.PublishInternal(TTaggregateTeventImplementation tevent) => Publish(tevent);
   TeventRouting ITeventiveInternals<TTaggregateTevent, TTaggregateTeventImplementation>.TeventAppliersInternal => TeventAppliers;

   TaggregateUnitOfWork? ITaggregateStoreInternals.UnitOfWork { set => _unitOfWork = value; }
   void ITaggregateStoreInternals.MakeReadOnly() => _isReadOnly = true;
   void ITaggregateStoreInternals.CompleteRestore() => _isBeingRestored = false;
   bool ITaggregateRestoreState.IsRestoringTaggregate => _isBeingRestored && !_isReadOnly;
   bool ITaggregateStoreInternals.HasPublicationFailure => _hasPublicationFailure;
   TaggregateDependencies ITaggregateStoreInternals.Dependencies => _dependencies;
   void ITaggregateStoreInternals.ContinueVersion(int version) => Version = version;
   Type ITaggregateStoreInternals.WrapperTeventImplementation => WrapperTeventImplementation;

   IObservable<ITaggregateTevent<ITaggregateTevent>> ITaggregate.TeventStream => _teventStream;
   IObservable<ITaggregateTevent<TTaggregateTevent>> ITaggregate<TTaggregateTevent>.TeventStream => _teventStream;

   void ITaggregate.LoadFromHistory(IEnumerable<ITaggregateTevent<ITaggregateTevent>> history) => ApplyHistory(history);
#pragma warning restore CA1033
}
