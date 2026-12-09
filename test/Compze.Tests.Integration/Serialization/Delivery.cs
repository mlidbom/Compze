using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Integration.Serialization;

interface IDestination;
union Destination(StreetAddress, CollectAtDepot, int, string, UnmappedAddress, IDomesticRoute, IInternationalRoute) : IDestination;
sealed class StreetAddress(string street) { public string Street { get; private set; } = street; }
sealed class CollectAtDepot;
sealed class UnmappedAddress;
interface IDomesticRoute;
interface IInternationalRoute;
sealed class PostalRoute(string code) : IDomesticRoute { public string Code { get; } = code; }
sealed class CrossBorderRoute : IDomesticRoute, IInternationalRoute;

class Delivery : Taggregate<Delivery, IDeliveryTevent, DeliveryTevent, ITaggregateTevent<IDeliveryTevent>, TaggregateTevent<DeliveryTevent>>,
                 ISnapshotable<Delivery, DeliverySnapshot>
{
   public Delivery(TaggregateDependencies dependencies) : base(dependencies) {}

   static readonly TeventRouting<Delivery, IDeliveryTevent> Appliers =
      DeclareAppliers(it => it.For<IDeliveryTevent.IBooked>(static (delivery, booked) => delivery.ShipTo = booked.ShipTo));
   protected override TeventRouting TeventAppliers => Appliers;
   public Destination ShipTo { get; private set; }

   internal static Delivery Book(ITaggregateStoreUpdater taggregates, EntityId id, Destination destination)
   {
      var delivery = taggregates.Create<Delivery>();
      delivery.Publish(new DeliveryBooked(id, destination));
      return delivery;
   }

   public DeliverySnapshot TakeSnapshot() => new(Id, ShipTo);

   public void RestoreFrom(DeliverySnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      ShipTo = snapshot.ShipTo;
   }
}

sealed class DeliverySnapshot(EntityId id, Destination destination)
{
   public EntityId Id { get; } = id;
   public Destination ShipTo { get; } = destination;
}

interface IDeliveryTevent : ITaggregateTeventWithIdentity
{
   interface IBooked : IDeliveryTevent, ITaggregateCreatedTevent { Destination ShipTo { get; } }
}
abstract class DeliveryTevent(EntityId id) : TaggregateTeventWithIdentity(id), IDeliveryTevent;
sealed class DeliveryBooked(EntityId id, Destination shipTo) : DeliveryTevent(id), IDeliveryTevent.IBooked
{
   readonly Destination _shipTo = shipTo;
   public Destination ShipTo => _shipTo;
}
