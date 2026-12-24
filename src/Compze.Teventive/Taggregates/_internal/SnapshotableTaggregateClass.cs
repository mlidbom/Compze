using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive._internal;

namespace Compze.Teventive.Taggregates._internal;

///<summary>A taggregate class whose instances are <see cref="ISnapshotable{TSelf,TSnapshot}"/>, as code that works with every such class<br/>
/// alike sees it: it builds empty instances of the class, takes snapshots of them, restores them from snapshots, copies them<br/>
/// through one, whatever the class's snapshot type.</summary>
///<remarks>A state store holds one for each class it persists. <see cref="SnapshotRoundTrip"/> checks a class through one,<br/>
/// so that what it checks is the copy the store makes.</remarks>
sealed class SnapshotableTaggregateClass
{
   readonly Func<ITaggregate> _createEmpty;
   readonly Func<ITaggregate, object> _takeSnapshot;
   readonly Action<ITaggregate, object> _restoreSnapshot;

   SnapshotableTaggregateClass(Type taggregateClass,
                           Type snapshotType,
                           Func<ITaggregate> createEmpty,
                           Func<ITaggregate, object> takeSnapshot,
                           Action<ITaggregate, object> restoreSnapshot)
   {
      Class = taggregateClass;
      SnapshotType = snapshotType;
      _createEmpty = createEmpty;
      _takeSnapshot = takeSnapshot;
      _restoreSnapshot = restoreSnapshot;
   }

   internal static SnapshotableTaggregateClass FromFactory<TTaggregate, TSnapshot>(Func<ISnapshotable<TTaggregate, TSnapshot>> createEmpty)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot> =>
      new(typeof(TTaggregate),
          typeof(TSnapshot),
          () => (TTaggregate)createEmpty(),
          taggregate => ((TTaggregate)taggregate).TakeSnapshot()._assert().NotNull(),
          (taggregate, snapshot) => ((TTaggregate)taggregate).RestoreFrom((TSnapshot)snapshot));

   ///<summary>The class itself: a taggregate is of this exact class, never of a subclass of it.</summary>
   internal Type Class { get; }

   ///<summary>The type of the class's snapshots, which its instances take and are restored from.</summary>
   internal Type SnapshotType { get; }

   internal object TakeSnapshot(ITaggregate taggregate) => _takeSnapshot(taggregate);

   ///<summary>A new, empty instance, as the class's declaration builds it.</summary>
   internal ITaggregate CreateInstance()
   {
      var instance = _createEmpty();
      State.Assert(instance.GetType() == Class, $"The factory declared for {Class.FullName} built a {instance.GetType().FullName}. Declare each taggregate class with a factory of its own.");
      return instance;
   }

   ///<summary>A new instance, holding the state <paramref name="snapshot"/> holds of the taggregate <paramref name="id"/>.</summary>
   internal ITaggregate Restore(EntityId id, object snapshot)
   {
      var restored = Restore(snapshot);
      State.Assert(restored.Id == id, $"{Class.FullName}.{nameof(ISnapshotable<,>.RestoreFrom)} restored taggregate {restored.Id} from a snapshot of taggregate {id}.");
      return restored;
   }

   ///<summary>A new instance, holding the state <paramref name="snapshot"/> holds, whichever taggregate that is: for a storage that<br/>
   /// learns a taggregate's id only from its snapshot. Its restore is over when this returns, so that code receiving the instance, such<br/>
   /// as a unit of work's, can't add entities to it without their tevents.</summary>
   internal ITaggregate Restore(object snapshot)
   {
      var restored = CreateInstance();
      _restoreSnapshot(restored, snapshot);
      State.Assert(restored.Version > 0, $"{Class.FullName}.{nameof(ISnapshotable<,>.RestoreFrom)} gave the instance no id. It must call RestoreIdentity first.");
      ((ITaggregateStoreInternals)restored).CompleteRestore();
      return restored;
   }

   ///<summary>A private copy of <paramref name="committed"/> for one unit of work, made through a snapshot: an instance of its own,<br/>
   /// with the same state and version.</summary>
   internal ITaggregate CreateCopy(ITaggregate committed)
   {
      var copy = Restore(committed.Id, TakeSnapshot(committed));
      ((ITaggregateStoreInternals)copy).ContinueVersion(committed.Version);
      return copy;
   }
}
