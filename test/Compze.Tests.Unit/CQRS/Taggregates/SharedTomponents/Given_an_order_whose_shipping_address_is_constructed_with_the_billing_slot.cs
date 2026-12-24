using Compze.Tests.Common.Teventive;
using Compze.Internals.Contracts.Exceptions;
using Compze.Must;
using Compze.Teventive;
using Compze.Teventive.Taggregates.Tevents;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.SharedTomponents;

///<summary>The slot a shared tomponent is constructed with is passed as a value the compiler can't tie to the member the tomponent is held in.<br/>
/// Constructed with another slot of its owner's class, the tomponent would publish as that slot's, and be applied the other tomponent's tevents.</summary>
public class Given_an_order_whose_shipping_address_is_constructed_with_the_billing_slot
{
   [XF] public void changing_its_shipping_street_throws_naming_the_billing_slot() =>
      Invoking(() => OrderWithMisassignedShippingSlot.Create().ShippingAddress.ChangeStreet("1 Harbour Road"))
        .Must().Throw<StateAssertionFailedException>()
        .Which.Message.Must().Contain(nameof(IOrderTevent.BillingAddress<>));

   [XF] public void loading_the_history_of_an_order_whose_shipping_street_changed_throws_naming_the_shipping_slot() =>
      Invoking(() => OrderWithMisassignedShippingSlot.LoadFromHistory(CreateOrderHistoryWithShippingStreetChange()))
        .Must().Throw<StateAssertionFailedException>()
        .Which.Message.Must().Contain(nameof(IOrderTevent.ShippingAddress<>));

   static IReadOnlyList<ITaggregateTevent<ITaggregateTevent>> CreateOrderHistoryWithShippingStreetChange()
   {
      var order = new OrderTaggregate(ContainerTaggregateDependencies.SystemClockDependencies);
      var published = new PublishedTeventRecorder(order);
      order.PublishCreated();
      order.ShippingAddress.ChangeStreet("1 Harbour Road");
      return published.All;
   }
}
