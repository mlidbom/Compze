using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.BaseClasses.Shared;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Unit.CQRS.Taggregates.SharedTomponents;

///<summary>An order whose shipping address is constructed with the BILLING slot by mistake, the copy-and-paste error the slots must refuse:<br/>
/// the shipping address would publish as the billing address, and its changes would be applied to the billing address.</summary>
class OrderWithItsShippingAddressInTheBillingSlot : Taggregate<OrderWithItsShippingAddressInTheBillingSlot, IOrderTevent, OrderTevent, IOrderTevent<IOrderTevent>, OrderTevent<OrderTevent>>
{
   static class Slots
   {
      internal static readonly SharedTomponentSlot<OrderWithItsShippingAddressInTheBillingSlot, IOrderTevent, OrderTevent, IPostalAddressTevent, IOrderTevent.ShippingAddress<IPostalAddressTevent>> Shipping =
         new(typeof(ShippingAddressTevent<>), static order => order.ShippingAddress);

      internal static readonly SharedTomponentSlot<OrderWithItsShippingAddressInTheBillingSlot, IOrderTevent, OrderTevent, IPostalAddressTevent, IOrderTevent.BillingAddress<IPostalAddressTevent>> Billing =
         new(typeof(BillingAddressTevent<>), static order => order.BillingAddress);
   }

   static readonly TeventRouting<OrderWithItsShippingAddressInTheBillingSlot, IOrderTevent> Appliers = DeclareAppliers(it => it
     .For<IOrderTevent.Created>(static (_, _) => {})
     .SharedTomponent(Slots.Shipping)
     .SharedTomponent(Slots.Billing));

   protected override TeventRouting TeventAppliers => Appliers;

   public PostalAddress ShippingAddress { get; }
   public PostalAddress BillingAddress { get; }

   OrderWithItsShippingAddressInTheBillingSlot(TaggregateDependencies dependencies) : base(dependencies)
   {
      ShippingAddress = new PostalAddress(Slots.Billing.BindTo(this));
      BillingAddress = new PostalAddress(Slots.Billing.BindTo(this));
   }

   public static OrderWithItsShippingAddressInTheBillingSlot Create()
   {
      var order = new OrderWithItsShippingAddressInTheBillingSlot(ContainerTaggregateDependencies.WithTheSystemClock);
      order.Publish(new OrderTevent.Created(EntityId.New()));
      return order;
   }

   public static OrderWithItsShippingAddressInTheBillingSlot LoadFromHistory(IEnumerable<ITaggregateTevent<ITaggregateTevent>> history)
   {
      var order = new OrderWithItsShippingAddressInTheBillingSlot(ContainerTaggregateDependencies.WithTheSystemClock);
      ((ITaggregate)order).LoadFromHistory(history);
      return order;
   }
}
