using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.BaseClasses.Shared;
using Compze.Teventive.Taggregates.Tevents;

// ReSharper disable ClassNeverInstantiated.Global
#pragma warning disable CA1812 // Avoid uninstantiated internal classes # used via reflection

namespace Compze.Tests.Unit.CQRS.Taggregates.SharedTomponents;

interface IOrderTevent : ITaggregateTevent
{
#pragma warning disable CA1715 // Nested tevent interface follows semantic events naming convention (compze.net/Compze/Teventive/Taggregates/_docs/tevent-naming.html)
   interface Created : IOrderTevent, ITaggregateCreatedTevent;
#pragma warning restore CA1715
}

interface IOrderTevent<out T> : ITaggregateTevent<T> where T : IOrderTevent;

class OrderTevent : TaggregateTevent, IOrderTevent
{
   protected OrderTevent() {}
   OrderTevent(EntityId taggregateId) : base(taggregateId) {}

   internal class Created(EntityId taggregateId) : OrderTevent(taggregateId), IOrderTevent.Created;
}

class OrderTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IOrderTevent<T> where T : IOrderTevent;

///<summary>The adopting wrapper tevent of the order's SHIPPING address slot: an <see cref="IOrderTevent"/> that adopts an<br/>
/// <see cref="IPostalAddressTevent"/> into the order's tevent hierarchy and identifies WHICH postal-address member published it.</summary>
interface IShippingAddressTevent<out T> : IOrderTevent, IPublisherTevent<T> where T : IPostalAddressTevent;

class ShippingAddressTevent<T>(T tevent) : OrderTevent, IShippingAddressTevent<T> where T : IPostalAddressTevent
{
   public T Tevent { get; } = tevent;
}

interface IBillingAddressTevent<out T> : IOrderTevent, IPublisherTevent<T> where T : IPostalAddressTevent;

class BillingAddressTevent<T>(T tevent) : OrderTevent, IBillingAddressTevent<T> where T : IPostalAddressTevent
{
   public T Tevent { get; } = tevent;
}

///<summary>The owner side of the shared tomponent fixture: an order with TWO members of the same shared tomponent type.<br/>
/// Only the slots' adopting wrapper tevent types tell the two apart - the inner tevent types are identical.</summary>
class OrderTaggregate : Taggregate<OrderTaggregate, IOrderTevent, OrderTevent, IOrderTevent<IOrderTevent>, OrderTevent<OrderTevent>>
{
   static class Slots
   {
      internal static readonly SharedTomponentSlot<OrderTaggregate, IOrderTevent, OrderTevent, IPostalAddressTevent, IShippingAddressTevent<IPostalAddressTevent>> Shipping =
         new(typeof(ShippingAddressTevent<>), static order => order.ShippingAddress);

      internal static readonly SharedTomponentSlot<OrderTaggregate, IOrderTevent, OrderTevent, IPostalAddressTevent, IBillingAddressTevent<IPostalAddressTevent>> Billing =
         new(typeof(BillingAddressTevent<>), static order => order.BillingAddress);
   }

   static readonly TeventRouting<OrderTaggregate, IOrderTevent> Appliers = DeclareAppliers(it => it
     .For<IOrderTevent.Created>(static (_, _) => {}) //The base class applies the taggregate id and version; the order has no state of its own from creation.
     .SharedTomponent(Slots.Shipping)
     .SharedTomponent(Slots.Billing));

   protected override TeventRouting TeventAppliers => Appliers;

   public PostalAddress ShippingAddress { get; }
   public PostalAddress BillingAddress { get; }

   internal OrderTaggregate(TaggregateDependencies dependencies) : base(dependencies)
   {
      ShippingAddress = new PostalAddress(Slots.Shipping.In(this));
      BillingAddress = new PostalAddress(Slots.Billing.In(this));
   }

   public static OrderTaggregate Create()
   {
      var order = new OrderTaggregate(ContainerTaggregateDependencies.WithTheSystemClock);
      order.PublishCreated();
      return order;
   }

   ///<summary>Makes this new, empty instance an order of its own id.</summary>
   internal void PublishCreated() => Publish(new OrderTevent.Created(EntityId.New()));

   public static OrderTaggregate LoadFromHistory(IEnumerable<ITaggregateTevent<ITaggregateTevent>> history)
   {
      var order = new OrderTaggregate(ContainerTaggregateDependencies.WithTheSystemClock);
      ((ITaggregate)order).LoadFromHistory(history);
      return order;
   }
}
