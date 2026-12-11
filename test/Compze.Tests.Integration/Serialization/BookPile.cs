using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.Tests.Integration.Serialization;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A pile of books: a taggregate whose snapshot holds the titles it was piled up with, <see cref="PiledTitles"/>, in each of the<br/>
/// BCL's collections that System.Text.Json writes, but can't read back as they were by adding the items one by one to an empty one, and<br/>
/// the titles marked as favourites, in whichever set the caller marks them with.</summary>
class BookPile : Taggregate<BookPile, IBookPileTevent, BookPileTevent, IBookPileTevent<IBookPileTevent>, BookPileTevent<BookPileTevent>>,
                 ISnapshotable<BookPile, BookPileSnapshot>
{
   public BookPile(TaggregateDependencies dependencies) : base(dependencies) {}

   static readonly TeventRouting<BookPile, IBookPileTevent> Appliers = DeclareAppliers(it => it
     .For<IBookPileTevent.IPiledUp>(static (pile, piledUp) => pile.Titles = PiledTitles.FromTheBottomUp(piledUp.TitlesFromTheBottomUp))
     .For<IBookPileTevent.IFavouritesMarked>(static (pile, marked) => pile.Favourites = marked.Favourites));

   protected override TeventRouting TeventAppliers => Appliers;

   public PiledTitles Titles { get; private set; } = PiledTitles.FromTheBottomUp([]);

   public IReadOnlySet<string> Favourites { get; private set; } = new HashSet<string>();

   public static BookPile PileUp(ITaggregateStoreUpdater taggregates, EntityId id, IReadOnlyList<string> titlesFromTheBottomUp)
   {
      var pile = taggregates.Create<BookPile>();
      pile.Publish(new BookPilePiledUp(id, titlesFromTheBottomUp));
      return pile;
   }

   public void MarkFavourites(IReadOnlySet<string> favourites) => Publish(new BookPileFavouritesMarked(Id, favourites));

   public BookPileSnapshot TakeSnapshot() => new(Id, Titles, Favourites);

   public void RestoreFrom(BookPileSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Titles = snapshot.Titles;
      Favourites = snapshot.Favourites;
   }
}

class BookPileSnapshot(EntityId id, PiledTitles titles, IReadOnlySet<string> favourites)
{
   public EntityId Id { get; } = id;
   public PiledTitles Titles { get; } = titles;
   public IReadOnlySet<string> Favourites { get; } = favourites;
}

///<summary>The titles a <see cref="BookPile"/> was piled up with, the same titles in each collection: the read-only wrappers, such as the<br/>
/// <see cref="ReadOnlyCollection{T}"/> that <see cref="List{T}.AsReadOnly"/> returns, which nothing can be added to, a<br/>
/// <see cref="ConcurrentBag{T}"/>, which System.Text.Json knows no way to add to, and the stacks, which adding the items in the order a stack<br/>
/// enumerates them, top first, would build upside down. Two are declared as the BCL's collection interfaces, as a consumer's member often is.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] class PiledTitles
{
   public static PiledTitles FromTheBottomUp(IReadOnlyList<string> titles)
   {
      var positionsFromTheBottom = new Dictionary<string, int>();
      for(var position = 0; position < titles.Count; position++) positionsFromTheBottom[titles[position]] = position;

      return new PiledTitles
             {
                InAReadOnlyCollection = titles.ToList().AsReadOnly(),
                InAReadOnlyCollectionDeclaredAsAnIReadOnlyList = titles.ToList().AsReadOnly(),
                AsNovelsInAReadOnlyCollectionOfBooks = titles.Select(Book (it) => new Novel { Title = it }).ToList().AsReadOnly(),
                InAReadOnlyObservableCollection = new ReadOnlyObservableCollection<string>([..titles]),
                InAReadOnlySet = new ReadOnlySet<string>(titles.ToHashSet()),
                PositionsFromTheBottomInAReadOnlyDictionary = positionsFromTheBottom.AsReadOnly(),
                PositionsFromTheBottomInAReadOnlyDictionaryDeclaredAsAnIReadOnlyDictionary = positionsFromTheBottom.AsReadOnly(),
                InAConcurrentBag = [..titles],
                InAStack = new Stack<string>(titles),
                InAnImmutableStack = ImmutableStack.CreateRange(titles),
                InAConcurrentStack = new ConcurrentStack<string>(titles)
             };
   }

   public ReadOnlyCollection<string> InAReadOnlyCollection { get; init; } = ReadOnlyCollection<string>.Empty;
   public IReadOnlyList<string> InAReadOnlyCollectionDeclaredAsAnIReadOnlyList { get; init; } = ReadOnlyCollection<string>.Empty;
   public ReadOnlyCollection<Book> AsNovelsInAReadOnlyCollectionOfBooks { get; init; } = ReadOnlyCollection<Book>.Empty;
   public ReadOnlyObservableCollection<string> InAReadOnlyObservableCollection { get; init; } = ReadOnlyObservableCollection<string>.Empty;
   public ReadOnlySet<string> InAReadOnlySet { get; init; } = ReadOnlySet<string>.Empty;
   public ReadOnlyDictionary<string, int> PositionsFromTheBottomInAReadOnlyDictionary { get; init; } = ReadOnlyDictionary<string, int>.Empty;
   public IReadOnlyDictionary<string, int> PositionsFromTheBottomInAReadOnlyDictionaryDeclaredAsAnIReadOnlyDictionary { get; init; } = ReadOnlyDictionary<string, int>.Empty;
   public ConcurrentBag<string> InAConcurrentBag { get; init; } = [];
   public Stack<string> InAStack { get; init; } = new();
   public ImmutableStack<string> InAnImmutableStack { get; init; } = ImmutableStack<string>.Empty;
   public ConcurrentStack<string> InAConcurrentStack { get; init; } = new();
}

interface IBookPileTevent<out T> : ITaggregateTevent<T> where T : IBookPileTevent;
interface IBookPileTevent : ITaggregateTevent
{
   interface IPiledUp : IBookPileTevent, ITaggregateCreatedTevent
   {
      IReadOnlyList<string> TitlesFromTheBottomUp { get; }
   }

   interface IFavouritesMarked : IBookPileTevent
   {
      IReadOnlySet<string> Favourites { get; }
   }
}

[UsedImplicitly] //Built by reflection, around each tevent the taggregate publishes.
class BookPileTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IBookPileTevent<T> where T : IBookPileTevent;

abstract class BookPileTevent : TaggregateTevent, IBookPileTevent
{
   protected BookPileTevent(EntityId taggregateId) : base(taggregateId) {}
}

class BookPilePiledUp(EntityId id, IReadOnlyList<string> titlesFromTheBottomUp) : BookPileTevent(id), IBookPileTevent.IPiledUp
{
   public IReadOnlyList<string> TitlesFromTheBottomUp { get; } = titlesFromTheBottomUp;
}

class BookPileFavouritesMarked(EntityId id, IReadOnlySet<string> favourites) : BookPileTevent(id), IBookPileTevent.IFavouritesMarked
{
   public IReadOnlySet<string> Favourites { get; } = favourites;
}
