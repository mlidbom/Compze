using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Teventive._internal;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.TeventStore._private;

///<summary>The tevent store as one of a container's taggregate stores: it persists each taggregate as its history in the<br/>
/// <see cref="ITeventStore"/>, and builds an instance from that history on request. What one unit of work changes is<br/>
/// in its <see cref="TeventStoreSession"/>.</summary>
///<remarks>The store retains a deleted taggregate's history, ending with its <see cref="ITaggregateDeletedTevent"/>.<br/>
/// The taggregate is absent from both individual lookups and <see cref="GetAllReferences{TTaggregate}"/>.</remarks>
sealed class TaggregateTeventStore : ITaggregateStore
{
   readonly TaggregateUnitsOfWork _unitsOfWork;
   readonly IReadOnlyDictionary<Type, Type> _teventsByClass;
   readonly TaggregateInstantiator _instantiator;

   internal TaggregateTeventStore(TeventStore teventStore, TaggregateUnitsOfWork unitsOfWork, IReadOnlyList<Type> taggregateClasses, TaggregateInstantiator instantiator)
   {
      TeventStore = teventStore;
      _unitsOfWork = unitsOfWork;
      _instantiator = instantiator;
      TaggregateClasses = taggregateClasses;
      _teventsByClass = taggregateClasses.ToDictionary(it => it, GetTeventInterface);
   }

   public string Name => "the tevent store";

   public IReadOnlyList<Type> TaggregateClasses { get; }

   internal TeventStore TeventStore { get; }

   ///<summary>Inside a unit of work that holds the taggregate, its instance. Otherwise one built from its history, read only.</summary>
   public TaggregateLookup<TTaggregate> Lookup<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.FindOrCreateReadUnitOfWork();
      using var call = unitOfWork?.Calls.BeginSynchronous();
      return unitOfWork?.FindSession(this) is TeventStoreSession session && session.TryGetHeld(id, out var held)
                ? TaggregateLookup<TTaggregate>.FromHeldInstance(id, held)
                : RestoreReadOnlyInstance<TTaggregate>(id, TeventStore.GetTaggregateHistory(id));
   }

   public ITaggregateReference<TTaggregate> GetReference<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate =>
      new TaggregateReference<TTaggregate>(this, id);

   ///<summary>The histories whose creation tevent is a tevent of the class, but for the deleted ones, read through the ambient<br/>
   /// transaction. The tevent store writes a unit of work's tevents at each publish, so a unit of work sees its own additions and<br/>
   /// deletions.</summary>
   public IReadOnlyCollection<ITaggregateReference<TTaggregate>> GetAllReferences<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      using var call = _unitsOfWork.FindOrCreateReadUnitOfWork()?.Calls.BeginSynchronous();
      var deleted = TeventStore.GetDeletedTaggregateIds();
      return [..TeventStore.StreamTaggregateIdsInCreationOrder(GetDistinctiveTeventInterface(GetDeclaredClass(typeof(TTaggregate))))
                           .Where(id => !deleted.Contains(id))
                           .Select(GetReference<TTaggregate>)];
   }

   public ITaggregateStoreSession NewSession(TaggregateUnitOfWork unitOfWork) => new TeventStoreSession(this, unitOfWork);

   ///<summary>The taggregate <paramref name="id"/> that <paramref name="history"/> is the history of, as a <typeparamref name="TTaggregate"/>,<br/>
   /// read only. None if the history is empty or ends with a deletion, since the store then holds no such taggregate.</summary>
   TaggregateLookup<TTaggregate> RestoreReadOnlyInstance<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate =>
      MakeReadOnly(RestoreInstance<TTaggregate>(id, history));

   ///<summary>The taggregate <paramref name="id"/> that <paramref name="history"/> is the history of, as a <typeparamref name="TTaggregate"/>,<br/>
   /// which may be changed. None if the history is empty or ends with a deletion, since the store then holds no such taggregate.</summary>
   internal TaggregateLookup<TTaggregate> RestoreInstance<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate =>
      history.None() || history[^1].Tevent is ITaggregateDeletedTevent ? TaggregateLookup<TTaggregate>.NotFound(id) : BuildFromHistory<TTaggregate>(id, history);

   ///<summary>The taggregate <paramref name="id"/> as it was after the tevents of <paramref name="history"/>, a deletion included, read<br/>
   /// only: a version of it, for a reader of its history. None if the history is empty.</summary>
   internal TaggregateLookup<TTaggregate> RestoreReadOnlyVersion<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate =>
      MakeReadOnly(history.None() ? TaggregateLookup<TTaggregate>.NotFound(id) : BuildFromHistory<TTaggregate>(id, history));

   static TaggregateLookup<TTaggregate> MakeReadOnly<TTaggregate>(TaggregateLookup<TTaggregate> lookup) where TTaggregate : class, ITaggregate
   {
      if(lookup.TaggregateOrNull is {} taggregate) ((ITaggregateStoreInternals)taggregate).MakeReadOnly();
      return lookup;
   }

   ///<summary>A new, empty <typeparamref name="TTaggregate"/>, built by the declaration of its class.</summary>
   internal TTaggregate CreateInstance<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      State.Assert(TaggregateClasses.Contains(typeof(TTaggregate)),
                   $"The tevent store persists no {typeof(TTaggregate).FullName}: it persists {string.Join(", ", TaggregateClasses.Select(it => it.FullName))}. Create a taggregate as the class declared where the store is composed.");
      return (TTaggregate)_instantiator.CreateInstance(typeof(TTaggregate));
   }

   ///<summary>The taggregate <paramref name="id"/> built from <paramref name="history"/>, if it is the history of a <typeparamref name="TTaggregate"/>.<br/>
   /// If the history belongs to another class, the lookup reports that mismatch.</summary>
   ///<remarks>The creation tevent identifies the class without a second read.</remarks>
   TaggregateLookup<TTaggregate> BuildFromHistory<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate
   {
      var taggregateClass = GetDeclaredClass(typeof(TTaggregate));
      var firstTevent = history[0].Tevent;
      if(!_teventsByClass[taggregateClass].IsInstanceOfType(firstTevent))
         return TaggregateLookup<TTaggregate>.ClassMismatch(id, FindDeclaredClassByCreationTevent(firstTevent));

      var taggregate = (TTaggregate)_instantiator.CreateInstance(taggregateClass);
      taggregate.LoadFromHistory(history);
      return TaggregateLookup<TTaggregate>.Found(id, taggregate);
   }

   ///<summary>The declared class identified by <paramref name="firstTevent"/>, or null if the creation tevent<br/>
   /// does not uniquely identify a class.</summary>
   Type? FindDeclaredClassByCreationTevent(ITaggregateTeventWithIdentity firstTevent)
   {
      var matchingClasses = _teventsByClass.Where(it => it.Value.IsInstanceOfType(firstTevent)).Select(it => it.Key).ToList();
      return matchingClasses.Count == 1 ? matchingClasses[0] : null;
   }

   ///<summary>The declared class for <paramref name="requestedClass"/>, either the requested class itself or<br/>
   /// the one declared class that derives from it. A history doesn't say what class it is the history of.</summary>
   Type GetDeclaredClass(Type requestedClass)
   {
      var candidates = TaggregateClasses.Where(it => it.IsAssignableTo(requestedClass)).ToList();
      State.Assert(candidates.Count == 1,
                   () => candidates.Count == 0
                            ? $"The tevent store persists no {requestedClass.FullName}: it persists {string.Join(", ", TaggregateClasses.Select(it => it.FullName))}. Declare the class where the store is composed."
                            : $"The tevent store persists several classes that are {requestedClass.FullName}: {string.Join(", ", candidates.Select(it => it.FullName))}. A history doesn't say which class it is the history of, so get the taggregate as its own class.");
      return candidates[0];
   }

   ///<summary>The tevents of <paramref name="taggregateClass"/>, which the creation tevent of each of its histories is. Asserts that no<br/>
   /// other declared class's tevents are such tevents too: a history doesn't say which class it is the history of.</summary>
   Type GetDistinctiveTeventInterface(Type taggregateClass)
   {
      var tevents = _teventsByClass[taggregateClass];
      var conflictingClasses = _teventsByClass.Where(it => it.Key != taggregateClass && it.Value.IsAssignableTo(tevents)).Select(it => it.Key.FullName).ToList();
      State.Assert(conflictingClasses.None(),
                   $"The tevent store can't distinguish the histories of {taggregateClass.FullName} from those of {string.Join(", ", conflictingClasses)}: their tevents are {tevents.FullName} too, and a history doesn't say which class it is the history of.");
      return tevents;
   }

   ///<summary>The tevent interface of <paramref name="taggregateClass"/>: the most derived of the tevent types of the<br/>
   /// <see cref="ITaggregate{TTevent}"/>s it implements.</summary>
   static Type GetTeventInterface(Type taggregateClass)
   {
      var teventTypes = taggregateClass.GetInterfaces()
                                       .Where(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(ITaggregate<>))
                                       .Select(it => it.GetGenericArguments()[0])
                                       .ToList();
      return teventTypes.Single(candidate => teventTypes.All(candidate.IsAssignableTo));
   }
}
