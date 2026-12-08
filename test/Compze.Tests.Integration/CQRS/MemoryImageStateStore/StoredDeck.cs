using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A deck of cards: a taggregate with entities, which its restore from a snapshot adds without their tevents.</summary>
class StoredDeck : Taggregate<StoredDeck, IStoredDeckTevent, StoredDeckTevent, IStoredDeckTevent<IStoredDeckTevent>, StoredDeckTevent<StoredDeckTevent>>,
                   ISnapshotable<StoredDeck, StoredDeckSnapshot>
{
   static readonly TeventRouting<StoredDeck, IStoredDeckTevent> Appliers = DeclareAppliers(it => it
     .IgnoreUnhandled<IStoredDeckTevent.Created>()
     .Entities(static deck => deck._cards));

   protected override TeventRouting TeventAppliers => Appliers;

   readonly StoredCard.ICollectionManager _cards;

   StoredDeck(TaggregateDependencies dependencies) : base(dependencies) => _cards = StoredCard.CreateSelfManagingCollection(this);

   public IReadOnlyEntityCollection<StoredCard> Cards => _cards.Entities;

   public static StoredDeck Create(ITaggregateStoreUpdater taggregates, EntityId id)
   {
      var deck = taggregates.Create<StoredDeck>();
      deck.PublishCreated(id);
      return deck;
   }

   ///<summary>Makes this new, empty instance the deck <paramref name="id"/>.</summary>
   public void PublishCreated(EntityId id) => Publish(new StoredDeckTevent.Created(id));

   ///<summary>A new, empty instance, to restore from a snapshot.</summary>
   internal static StoredDeck Empty(TaggregateDependencies dependencies) => new(dependencies);

   public StoredCard AddCard(string text) => _cards.AddByPublishing(new StoredDeckTevent.Card.Added(EntityId.New(), text));

   ///<summary>Adds a card without its tevent, as a restore does: for the specification that only a restore may.</summary>
   internal StoredCard AddARestoredCard() => _cards.AddWhileRestoring(EntityId.New());

   public StoredDeckSnapshot TakeSnapshot() => new(Id, [..Cards.InCreationOrder.Select(it => it.TakeSnapshot())]);

   public void RestoreFrom(StoredDeckSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      foreach(var card in snapshot.Cards) _cards.AddWhileRestoring(card.Id).RestoreFrom(card);
   }
}

///<summary>A card of a <see cref="StoredDeck"/>.</summary>
class StoredCard : StoredDeck.Entity<StoredCard, IStoredDeckTevent.Card, StoredDeckTevent.Card, IStoredDeckTevent.Card.Added, StoredDeckTevent.Card.IdGetterSetter>
{
   static readonly TeventRouting<StoredCard, IStoredDeckTevent.Card> CardAppliers = DeclareAppliers(it => it
     .For<IStoredDeckTevent.Card.Added>(static (card, tevent) => card.Text = tevent.Text));

   protected override TeventRouting TeventAppliers => CardAppliers;

   public StoredCard(StoredDeck deck) : base(deck) {}

   public string Text { get; private set; } = "";

   internal StoredCardSnapshot TakeSnapshot() => new(Id, Text);
   internal void RestoreFrom(StoredCardSnapshot snapshot) => Text = snapshot.Text;
}

class StoredDeckSnapshot(EntityId id, IReadOnlyList<StoredCardSnapshot> cards)
{
   public EntityId Id { get; } = id;
   public IReadOnlyList<StoredCardSnapshot> Cards { get; } = cards;
}

class StoredCardSnapshot(EntityId id, string text)
{
   public EntityId Id { get; } = id;
   public string Text { get; } = text;
}

interface IStoredDeckTevent<out T> : ITaggregateTevent<T> where T : IStoredDeckTevent;

interface IStoredDeckTevent : ITaggregateTevent
{
#pragma warning disable CA1715 // Nested tevent interfaces follow the semantic events naming convention
   interface Created : IStoredDeckTevent, ITaggregateCreatedTevent;

   interface Card : IStoredDeckTevent
   {
      EntityId CardId { get; }

      interface Added : Card
      {
         string Text { get; }
      }
   }
#pragma warning restore CA1715
}

[UsedImplicitly] //Built by reflection, around each tevent the taggregate publishes.
class StoredDeckTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IStoredDeckTevent<T> where T : IStoredDeckTevent;

abstract class StoredDeckTevent : TaggregateTevent, IStoredDeckTevent
{
   protected StoredDeckTevent() {}
   protected StoredDeckTevent(EntityId taggregateId) : base(taggregateId) {}

   internal sealed class Created(EntityId id) : StoredDeckTevent(id), IStoredDeckTevent.Created;

   internal abstract class Card : StoredDeckTevent, IStoredDeckTevent.Card
   {
      public EntityId CardId { get; private set; } = null!;

      [UsedImplicitly] internal sealed class IdGetterSetter : IGetSetTaggregateEntityTeventEntityId<Card, IStoredDeckTevent.Card>
      {
         public void SetEntityId(Card tevent, EntityId id) => tevent.CardId = id;
         public EntityId GetId(IStoredDeckTevent.Card tevent) => tevent.CardId;
      }

      internal sealed class Added : Card, IStoredDeckTevent.Card.Added
      {
         public Added(EntityId cardId, string text)
         {
            CardId = cardId;
            Text = text;
         }

         public string Text { get; }
      }
   }
}
