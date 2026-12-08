using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Internals.SystemCE.LinqCE;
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
/// neither got nor in <see cref="ReferencesToAll{TTaggregate}"/>.</remarks>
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
   public bool TryGet<TTaggregate>(EntityId id, [NotNullWhen(true)] out TTaggregate? taggregate) where TTaggregate : class, ITaggregate
   {
      var unitOfWork = _unitsOfWork.ForReading();
      using var call = unitOfWork?.Calls.BeginSynchronous();
      if(unitOfWork?.ExistingSessionOf(this) is TeventStoreSession session && session.TryGetHeld(id, out var held))
      {
         taggregate = held == null ? null : AsRequested<TTaggregate>(held);
         return taggregate != null;
      }

      taggregate = ReadOnlyInstanceFrom<TTaggregate>(TeventStore.GetTaggregateHistory(id));
      return taggregate != null;
   }

   public ITaggregateReference<TTaggregate> Reference<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate =>
      new TaggregateReference<TTaggregate>(this, id);

   ///<summary>The histories whose creation tevent is a tevent of the class, but for the deleted ones, read through the ambient<br/>
   /// transaction. The tevent store writes a unit of work's tevents at each publish, so a unit of work sees its own additions and<br/>
   /// deletions.</summary>
   public IReadOnlyCollection<ITaggregateReference<TTaggregate>> ReferencesToAll<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      using var call = _unitsOfWork.ForReading()?.Calls.BeginSynchronous();
      var deleted = TeventStore.IdsOfDeletedTaggregates();
      return [..TeventStore.StreamTaggregateIdsInCreationOrder(TeventsTellingApartTheHistoriesOf(ClassToBuildAs(typeof(TTaggregate))))
                           .Where(id => !deleted.Contains(id))
                           .Select(Reference<TTaggregate>)];
   }

   public ITaggregateStoreSession NewSession(TaggregateUnitOfWork unitOfWork) => new TeventStoreSession(this, unitOfWork);

   ///<summary>The taggregate <paramref name="history"/> is the history of, as a <typeparamref name="TTaggregate"/>, read only. Null if<br/>
   /// the history is empty or ends with a deletion, since the store then holds no such taggregate.</summary>
   TTaggregate? ReadOnlyInstanceFrom<TTaggregate>(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate
   {
      var taggregate = InstanceFrom<TTaggregate>(history);
      if(taggregate != null) ((ITaggregateStoreInternals)taggregate).MakeReadOnly();
      return taggregate;
   }

   ///<summary>The taggregate <paramref name="history"/> is the history of, as a <typeparamref name="TTaggregate"/>, which may be changed.<br/>
   /// Null if the history is empty or ends with a deletion, since the store then holds no such taggregate.</summary>
   internal TTaggregate? InstanceFrom<TTaggregate>(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate =>
      history.None() || history[^1].Tevent is ITaggregateDeletedTevent ? null : Built<TTaggregate>(history);

   ///<summary>The taggregate as it was after the tevents of <paramref name="history"/>, a deletion included, read only: a version of<br/>
   /// it, for a reader of its history.</summary>
   internal TTaggregate ReadOnlyVersionFrom<TTaggregate>(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate
   {
      State.Assert(history.Any(), () => "A version of a taggregate is built from one tevent of its history at least.");
      var taggregate = Built<TTaggregate>(history);
      ((ITaggregateStoreInternals)taggregate).MakeReadOnly();
      return taggregate;
   }

   ///<summary>A new, empty <typeparamref name="TTaggregate"/>, built by the declaration of its class.</summary>
   internal TTaggregate NewInstance<TTaggregate>() where TTaggregate : class, ITaggregate
   {
      State.Assert(TaggregateClasses.Contains(typeof(TTaggregate)),
                   () => $"The tevent store keeps no {typeof(TTaggregate).FullName}: it keeps {string.Join(", ", TaggregateClasses.Select(it => it.FullName))}. Create a taggregate as the class declared where the store is composed.");
      return (TTaggregate)_instantiator.NewInstanceOf(typeof(TTaggregate));
   }

   TTaggregate Built<TTaggregate>(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) where TTaggregate : class, ITaggregate
   {
      var taggregateClass = ClassToBuildAs(typeof(TTaggregate));
      AssertIsAHistoryOf(taggregateClass, typeof(TTaggregate), history);
      var taggregate = (TTaggregate)_instantiator.NewInstanceOf(taggregateClass);
      taggregate.LoadFromHistory(history);
      return taggregate;
   }

   ///<summary>Asserts that <paramref name="history"/> begins with a tevent of <paramref name="taggregateClass"/>, the class a taggregate<br/>
   /// asked for as <paramref name="requestedClass"/> is built as. A history of another class, such as a vocab's asked for as a sentence,<br/>
   /// would otherwise fail in the replay, with an exception that names neither the taggregate nor either class.</summary>
   ///<remarks>It checks the history the store has already read, so it costs no further read.</remarks>
   void AssertIsAHistoryOf(Type taggregateClass, Type requestedClass, IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history)
   {
      var firstTevent = history[0].Tevent;
      State.Assert(_teventsByClass[taggregateClass].IsInstanceOfType(firstTevent), () => WhyItIsNotA(requestedClass, taggregateClass, firstTevent));
   }

   ///<summary>Why the taggregate whose history begins with <paramref name="firstTevent"/> is not a <paramref name="requestedClass"/>: it is<br/>
   /// the one declared class whose tevents the history holds, or, when the declared classes don't tell it apart, its history begins<br/>
   /// with a tevent that is not one of <paramref name="taggregateClass"/>'s.</summary>
   string WhyItIsNotA(Type requestedClass, Type taggregateClass, ITaggregateTeventWithIdentity firstTevent)
   {
      var classesWithSuchTevents = _teventsByClass.Where(it => it.Value.IsInstanceOfType(firstTevent)).Select(it => it.Key).ToList();
      return classesWithSuchTevents.Count == 1
                ? $"Taggregate {firstTevent.TaggregateId} is a {classesWithSuchTevents[0].FullName}, not a {requestedClass.FullName}."
                : $"Taggregate {firstTevent.TaggregateId} is not a {requestedClass.FullName}: its history begins with a {firstTevent.GetType().FullName}, which is not one of the tevents of {taggregateClass.FullName}.";
   }

   ///<summary>The class this store declares that a taggregate asked for as <paramref name="requestedClass"/> is: that class itself, or<br/>
   /// the one declared class that derives from it. A history doesn't say what class it is the history of.</summary>
   Type ClassToBuildAs(Type requestedClass)
   {
      var candidates = TaggregateClasses.Where(it => it.IsAssignableTo(requestedClass)).ToList();
      State.Assert(candidates.Count == 1,
                   () => candidates.Count == 0
                            ? $"The tevent store keeps no {requestedClass.FullName}: it keeps {string.Join(", ", TaggregateClasses.Select(it => it.FullName))}. Declare the class where the store is composed."
                            : $"The tevent store keeps several classes that are {requestedClass.FullName}: {string.Join(", ", candidates.Select(it => it.FullName))}. A history doesn't say which class it is the history of, so get the taggregate as its own class.");
      return candidates[0];
   }

   ///<summary>The tevents of <paramref name="taggregateClass"/>, which the creation tevent of each of its histories is. Asserts that no<br/>
   /// other declared class's tevents are such tevents too: a history doesn't say which class it is the history of.</summary>
   Type TeventsTellingApartTheHistoriesOf(Type taggregateClass)
   {
      var tevents = _teventsByClass[taggregateClass];
      var otherClassesWithSuchTevents = _teventsByClass.Where(it => it.Key != taggregateClass && it.Value.IsAssignableTo(tevents)).Select(it => it.Key.FullName).ToList();
      State.Assert(otherClassesWithSuchTevents.None(),
                   () => $"The tevent store can't tell the histories of {taggregateClass.FullName} from those of {string.Join(", ", otherClassesWithSuchTevents)}: their tevents are {tevents.FullName} too, and a history doesn't say which class it is the history of.");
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

   internal static TTaggregate AsRequested<TTaggregate>(ITaggregate taggregate) where TTaggregate : class, ITaggregate
   {
      State.Assert(taggregate is TTaggregate, () => $"Taggregate {taggregate.Id} is a {taggregate.GetType().FullName}, not a {typeof(TTaggregate).FullName}.");
      return (TTaggregate)taggregate;
   }
}
