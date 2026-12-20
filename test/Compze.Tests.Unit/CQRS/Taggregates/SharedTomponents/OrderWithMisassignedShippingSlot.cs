using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.BaseClasses.Shared;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Unit.CQRS.Taggregates.SharedTomponents;

///<summary>An order whose shipping address is constructed with the BILLING slot by mistake, the copy-and-paste error the slots must reject:<br/>
/// the shipping address would publish as the billing address, and its changes would be applied to the billing address.</summary>
class OrderWithMisassignedShippingSlot : Taggregate<OrderWithMisassignedShippingSlot, IOrderTevent, OrderTevent, IOrderTevent<IOrderTevent>, OrderTevent<OrderTevent>>
{
   static class Slots
   {
      internal static readonly SharedTomponentSlot<OrderWithMisassignedShippingSlot, IOrderTevent, OrderTevent, IPostalAddressTevent, IOrderTevent.ShippingAddress<IPostalAddressTevent>> Shipping =
         new(typeof(ShippingAddressTevent<>), static order => order.ShippingAddress);

      internal static readonly SharedTomponentSlot<OrderWithMisassignedShippingSlot, IOrderTevent, OrderTevent, IPostalAddressTevent, IOrderTevent.BillingAddress<IPostalAddressTevent>> Billing =
         new(typeof(BillingAddressTevent<>), static order => order.BillingAddress);
   }

   static readonly TeventRouting<OrderWithMisassignedShippingSlot, IOrderTevent> Appliers = DeclareAppliers(it => it
     .For<IOrderTevent.Created>(static (_, _) => {})
     .SharedTomponent(Slots.Shipping)
     .SharedTomponent(Slots.Billing));

   protected override TeventRouting TeventAppliers => Appliers;

   public PostalAddress ShippingAddress { get; }
   public PostalAddress BillingAddress { get; }

   OrderWithMisassignedShippingSlot(TaggregateDependencies dependencies) : base(dependencies)
   {
      ShippingAddress = new PostalAddress(Slots.Billing.BindTo(this));
      BillingAddress = new PostalAddress(Slots.Billing.BindTo(this));
   }

   public static OrderWithMisassignedShippingSlot Create()
   {
      var order = new OrderWithMisassignedShippingSlot(ContainerTaggregateDependencies.SystemClockDependencies);
      order.Publish(new OrderTevent.Created(EntityId.New()));
      return order;
   }

   public static OrderWithMisassignedShippingSlot LoadFromHistory(IEnumerable<ITaggregateTevent<ITaggregateTevent>> history)
   {
      var order = new OrderWithMisassignedShippingSlot(ContainerTaggregateDependencies.SystemClockDependencies);
      ((ITaggregate)order).LoadFromHistory(history);
      return order;
   }
}
