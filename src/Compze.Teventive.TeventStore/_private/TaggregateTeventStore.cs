using Compze.Abstractions;
using Compze.Contracts;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Teventive._internal;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.TeventStore._private;

///<summary>The tevent store as one of a container's taggregate stores: it keeps each taggregate as its history, in the<br/>
/// <see cref="ITeventStore"/>, and builds an instance from that history whenever one is asked for. What one unit of work changes is<br/>
/// in its <see cref="TeventStoreSession"/>.</summary>
///<remarks>A deleted taggregate's history is kept, ending with its <see cref="ITaggregateDeletedTevent"/>, and is no taggregate: it is<br/>
/// neither got nor in <see cref="GetAllReferences{TTaggregate}"/>.</remarks>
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
      _teventsByClass = taggregateClasses.ToDictionary(it => it, TeventsOf);
   }

   public string Name => "the tevent store";

   public IReadOnlyList<Type> TaggregateClasses { get; }

   internal TeventStore TeventStore { get; }

   ///<summary>Inside a unit of work that holds the taggregate, its instance. Otherwise one built from its history, read only.</summary>
   public TaggregateLookup<TTaggregate> Lookup<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.ForReading();
      using var call = unitOfWork?.Calls.BeginSynchronous();
      return unitOfWork?.ExistingSessionOf(this) is TeventStoreSession session && session.TryGetHeld(id, out var held)
                ? TaggregateLookup<TTaggregate>.ForTheInstanceHeld(id, held)
                : ReadOnlyInstanceFrom<TTaggregate>(id, TeventStore.GetTaggregateHistory(id));
   }

   public ITaggregateReference<TTaggregate> GetReference<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate =>
      new TaggregateReference<TTaggregate>(this, id);

   ///<summary>The histories whose creation tevent is a tevent of the class, but for the deleted ones, read through the ambient<br/>
   /// transaction. The tevent store writes a unit of work's tevents at each publish, so a unit of work sees its own additions and<br/>
   /// deletions.</summary>
   public IReadOnlyCollection<ITaggregateReference<TTaggregate>> GetAllReferences<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      using var call = _unitsOfWork.ForReading()?.Calls.BeginSynchronous();
      var deleted = TeventStore.IdsOfDeletedTaggregates();
      return [..TeventStore.StreamTaggregateIdsInCreationOrder(TeventsTellingApartTheHistoriesOf(ClassToBuildAs(typeof(TTaggregate))))
                           .Where(id => !deleted.Contains(id))
                           .Select(GetReference<TTaggregate>)];
   }

   public ITaggregateStoreSession NewSession(TaggregateUnitOfWork unitOfWork) => new TeventStoreSession(this, unitOfWork);

   ///<summary>The taggregate <paramref name="id"/> that <paramref name="history"/> is the history of, as a <typeparamref name="TTaggregate"/>,<br/>
   /// read only. None if the history is empty or ends with a deletion, since the store then holds no such taggregate.</summary>
   TaggregateLookup<TTaggregate> ReadOnlyInstanceFrom<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate =>
      MadeReadOnly(InstanceFrom<TTaggregate>(id, history));

   ///<summary>The taggregate <paramref name="id"/> that <paramref name="history"/> is the history of, as a <typeparamref name="TTaggregate"/>,<br/>
   /// which may be changed. None if the history is empty or ends with a deletion, since the store then holds no such taggregate.</summary>
   internal TaggregateLookup<TTaggregate> InstanceFrom<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate =>
      history.None() || history[^1].Tevent is ITaggregateDeletedTevent ? TaggregateLookup<TTaggregate>.NotHeld(id) : Built<TTaggregate>(id, history);

   ///<summary>The taggregate <paramref name="id"/> as it was after the tevents of <paramref name="history"/>, a deletion included, read<br/>
   /// only: a version of it, for a reader of its history. None if the history is empty.</summary>
   internal TaggregateLookup<TTaggregate> ReadOnlyVersionFrom<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate =>
      MadeReadOnly(history.None() ? TaggregateLookup<TTaggregate>.NotHeld(id) : Built<TTaggregate>(id, history));

   static TaggregateLookup<TTaggregate> MadeReadOnly<TTaggregate>(TaggregateLookup<TTaggregate> lookup) where TTaggregate : class, ITaggregate
   {
      if(lookup.TaggregateOrNull is {} taggregate) ((ITaggregateStoreInternals)taggregate).MakeReadOnly();
      return lookup;
   }

   ///<summary>A new, empty <typeparamref name="TTaggregate"/>, built by the declaration of its class.</summary>
   internal TTaggregate NewInstance<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      State.Assert(TaggregateClasses.Contains(typeof(TTaggregate)),
                   $"The tevent store persists no {typeof(TTaggregate).FullName}: it persists {string.Join(", ", TaggregateClasses.Select(it => it.FullName))}. Create a taggregate as the class declared where the store is composed.");
      return (TTaggregate)_instantiator.NewInstanceOf(typeof(TTaggregate));
   }

   ///<summary>The taggregate <paramref name="id"/> built from <paramref name="history"/>, if it is the history of a <typeparamref name="TTaggregate"/>.<br/>
   /// A history of another class, such as a vocab's asked for as a sentence, is none, as for an id the store holds no history of.</summary>
   ///<remarks>It tells the class from the history's first tevent, which the store has already read, so it costs no further read.</remarks>
   TaggregateLookup<TTaggregate> Built<TTaggregate>(EntityId id, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate
   {
      var taggregateClass = ClassToBuildAs(typeof(TTaggregate));
      var firstTevent = history[0].Tevent;
      if(!_teventsByClass[taggregateClass].IsInstanceOfType(firstTevent))
         return TaggregateLookup<TTaggregate>.HeldAsAnotherClass(id, DeclaredClassOfTheHistoryBeginningWith(firstTevent));

      var taggregate = (TTaggregate)_instantiator.NewInstanceOf(taggregateClass);
      taggregate.LoadFromHistory(history);
      return TaggregateLookup<TTaggregate>.Found(id, taggregate);
   }

   ///<summary>The one declared class whose tevents <paramref name="firstTevent"/> is, so whose history it begins; null when the declared<br/>
   /// classes don't tell it apart.</summary>
   Type? DeclaredClassOfTheHistoryBeginningWith(ITaggregateTeventWithIdentity firstTevent)
   {
      var classesWithSuchTevents = _teventsByClass.Where(it => it.Value.IsInstanceOfType(firstTevent)).Select(it => it.Key).ToList();
      return classesWithSuchTevents.Count == 1 ? classesWithSuchTevents[0] : null;
   }

   ///<summary>The class this store declares that a taggregate asked for as <paramref name="requestedClass"/> is: that class itself, or<br/>
   /// the one declared class that derives from it. A history doesn't say what class it is the history of.</summary>
   Type ClassToBuildAs(Type requestedClass)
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
   Type TeventsTellingApartTheHistoriesOf(Type taggregateClass)
   {
      var tevents = _teventsByClass[taggregateClass];
      var otherClassesWithSuchTevents = _teventsByClass.Where(it => it.Key != taggregateClass && it.Value.IsAssignableTo(tevents)).Select(it => it.Key.FullName).ToList();
      State.Assert(otherClassesWithSuchTevents.None(),
                   $"The tevent store can't tell the histories of {taggregateClass.FullName} from those of {string.Join(", ", otherClassesWithSuchTevents)}: their tevents are {tevents.FullName} too, and a history doesn't say which class it is the history of.");
      return tevents;
   }

   ///<summary>The tevent interface of <paramref name="taggregateClass"/>: the most derived of the tevent types of the<br/>
   /// <see cref="ITaggregate{TTevent}"/>s it implements.</summary>
   static Type TeventsOf(Type taggregateClass)
   {
      var teventTypes = taggregateClass.GetInterfaces()
                                       .Where(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(ITaggregate<>))
                                       .Select(it => it.GetGenericArguments()[0])
                                       .ToList();
      return teventTypes.Single(candidate => teventTypes.All(candidate.IsAssignableTo));
   }
}
