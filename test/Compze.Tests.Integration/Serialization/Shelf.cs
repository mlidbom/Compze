using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.Tests.Integration.Serialization;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A shelf: a taggregate whose snapshot holds what it was stocked with, <see cref="ShelfContents"/>, in collections declared as the<br/>
/// BCL's collection interfaces.</summary>
class Shelf : Taggregate<Shelf, IShelfTevent, ShelfTevent, IShelfTevent<IShelfTevent>, ShelfTevent<ShelfTevent>>,
              ISnapshotable<Shelf, ShelfSnapshot>
{
   public Shelf(TaggregateDependencies dependencies) : base(dependencies) {}

   static readonly TeventRouting<Shelf, IShelfTevent> Appliers = DeclareAppliers(it => it
     .For<IShelfTevent.IStocked>(static (shelf, stocked) => shelf.Contents = stocked.Contents));

   protected override TeventRouting TeventAppliers => Appliers;

   public ShelfContents Contents { get; private set; } = new();

   public static Shelf Stock(ITaggregateStoreUpdater taggregates, EntityId id, ShelfContents contents)
   {
      var shelf = taggregates.Create<Shelf>();
      shelf.Publish(new ShelfStocked(id, contents));
      return shelf;
   }

   public ShelfSnapshot TakeSnapshot() => new(Id, Contents);

   public void RestoreFrom(ShelfSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Contents = snapshot.Contents;
   }
}

class ShelfSnapshot(EntityId id, ShelfContents contents)
{
   public EntityId Id { get; } = id;
   public ShelfContents Contents { get; } = contents;
}

///<summary>What a <see cref="Shelf"/> is stocked with: <see cref="Colour"/>s and <see cref="Label"/>s, which no type mapper maps, titles and<br/>
/// authors of the BCL's types, <see cref="Book"/>s, and crates of its own, each in a collection declared as one of the BCL's collection<br/>
/// interfaces. Each is empty, made by the empty collection expression, unless the shelf is stocked with something.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] class ShelfContents
{
   public IReadOnlyList<Colour> Colours { get; init; } = [];
   public IList<Label> Labels { get; init; } = [];
   public IReadOnlySet<Colour> ColoursOnSale { get; init; } = new HashSet<Colour>();
   public IReadOnlyDictionary<Colour, Label> LabelsByColour { get; init; } = new Dictionary<Colour, Label>();
   public IReadOnlyList<string> Titles { get; init; } = [];
   public IReadOnlySet<string> Authors { get; init; } = new HashSet<string>();
   public IReadOnlyDictionary<string, int> CopiesByTitle { get; init; } = new Dictionary<string, int>();
   public IReadOnlyList<Book> Books { get; init; } = [];
   public IReadOnlyCollection<Colour> ColoursInACrate { get; init; } = [];
   public IReadOnlyCollection<string> TitlesInACrate { get; init; } = [];
}

enum Colour { Red, Green, Blue }

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] class Label
{
   public string Text { get; init; } = "";
}

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] class Book
{
   public string Title { get; init; } = "";
}

sealed class Novel : Book;

///<summary>A collection of the consumer's own, which Compze's serializer writes with its <c>$type</c>, wherever it is.</summary>
sealed class Crate<T> : List<T>;

interface IShelfTevent<out T> : ITaggregateTevent<T> where T : IShelfTevent;
interface IShelfTevent : ITaggregateTevent
{
   interface IStocked : IShelfTevent, ITaggregateCreatedTevent
   {
      ShelfContents Contents { get; }
   }
}

[UsedImplicitly] //Built by reflection, around each tevent the taggregate publishes.
class ShelfTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IShelfTevent<T> where T : IShelfTevent;

abstract class ShelfTevent : TaggregateTevent, IShelfTevent
{
   protected ShelfTevent(EntityId taggregateId) : base(taggregateId) {}
}

class ShelfStocked(EntityId id, ShelfContents contents) : ShelfTevent(id), IShelfTevent.IStocked
{
   public ShelfContents Contents { get; } = contents;
}
