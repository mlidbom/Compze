using Compze.Tests.Infrastructure.Teventive;
using Compze.Must;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates.Tevents;
using Compze.xUnitBDD;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.SharedTomponents;

///<summary>Shared tomponents through one taggregate: an order owns TWO <see cref="PostalAddress"/> members whose inner tevent types are identical,<br/>
/// so ONLY each slot's adopting wrapper tevent (<see cref="IShippingAddressTevent{T}"/> vs <see cref="IBillingAddressTevent{T}"/>) distinguishes them -<br/>
/// for routing tevents back to the right member, for what history records, and for what subscribers can subscribe to.</summary>
public class Given_an_order_taggregate_with_shipping_and_billing_shared_postal_address_tomponents
{
   readonly OrderTaggregate _order = new(ContainerTaggregateDependencies.SystemClockDependencies);
   readonly PublishedTeventRecorder _published;

   public Given_an_order_taggregate_with_shipping_and_billing_shared_postal_address_tomponents()
   {
      _published = new PublishedTeventRecorder(_order);
      _order.PublishCreated();
   }

   public class after_the_shipping_address_street_changes : Given_an_order_taggregate_with_shipping_and_billing_shared_postal_address_tomponents
   {
      readonly ITaggregateTevent<ITaggregateTevent> _publishedShippingChangeTevent;

      public after_the_shipping_address_street_changes()
      {
         _order.ShippingAddress.ChangeStreet("221B Baker Street");
         _publishedShippingChangeTevent = _published.All[^1];
      }

      [XF] public void the_shipping_address_applies_the_change() => _order.ShippingAddress.Street.Must().NotBeNull().Be("221B Baker Street");
      [XF] public void the_billing_address_is_unaffected() => _order.BillingAddress.Street.Must().BeNull();

      [XF] public void the_published_tevent_is_the_orders_wrapping_of_the_shipping_slots_adoption_of_the_change() =>
         (_publishedShippingChangeTevent is IOrderTevent<IOrderTevent.ShippingAddress<IPostalAddressTevent.Changed>>).Must().BeTrue();

      [XF] public void the_published_tevent_does_not_identify_the_billing_slot() =>
         (_publishedShippingChangeTevent is IOrderTevent<IOrderTevent.BillingAddress<IPostalAddressTevent.Changed>>).Must().BeFalse();

      public class and_the_published_change_is_dispatched_to_subscribers : after_the_shipping_address_street_changes
      {
         readonly List<IPostalAddressTevent.Changed> _receivedByFullPublicationPathSubscriber = [];
         readonly List<IPostalAddressTevent.Changed> _receivedByShippingSlotSubscriber = [];
         readonly List<IPostalAddressTevent.Changed> _receivedByBareInnerTeventSubscriber = [];

         public and_the_published_change_is_dispatched_to_subscribers()
         {
            var dispatcher = IMutableTeventDispatcher<ITevent>.New();
            dispatcher.Register()
                      .ForWrapped<IOrderTevent<IOrderTevent.ShippingAddress<IPostalAddressTevent.Changed>>>(wrapped => _receivedByFullPublicationPathSubscriber.Add(wrapped.Tevent.Tevent))
                      .ForWrapped<IPublisherTevent<IOrderTevent.ShippingAddress<IPostalAddressTevent.Changed>>>(wrapped => _receivedByShippingSlotSubscriber.Add(wrapped.Tevent.Tevent))
                      .For<IPostalAddressTevent.Changed>(_receivedByBareInnerTeventSubscriber.Add);

            dispatcher.Dispatch(_publishedShippingChangeTevent);
         }

         [XF] public void the_subscriber_to_the_full_publication_path_receives_the_change() => _receivedByFullPublicationPathSubscriber.Single().Street.Must().Be("221B Baker Street");

         [XF] public void the_subscriber_to_the_shipping_slot_regardless_of_owner_wrapper_receives_the_same_change() =>
            _receivedByShippingSlotSubscriber.Single().Must().ReferenceEqual(_receivedByFullPublicationPathSubscriber.Single());

         ///<summary>Routing auto-translates and unwraps exactly ONE publisher-wrapper level; an adopted tevent is two levels deep,<br/>
         /// so subscribing to the bare inner tevent type does not match it - subscribe at a grain the wrapped type structure expresses.</summary>
         [XF] public void the_subscriber_to_the_bare_inner_tevent_type_receives_nothing() => _receivedByBareInnerTeventSubscriber.Must().BeEmpty();
      }

      public class and_a_new_order_instance_is_loaded_from_the_tevents_it_published : after_the_shipping_address_street_changes
      {
         readonly OrderTaggregate _reloadedOrder;

         public and_a_new_order_instance_is_loaded_from_the_tevents_it_published() => _reloadedOrder = OrderTaggregate.LoadFromHistory(_published.All);

         [XF] public void the_reloaded_shipping_address_street_is_restored() => _reloadedOrder.ShippingAddress.Street.Must().NotBeNull().Be("221B Baker Street");
         [XF] public void the_reloaded_billing_address_is_still_unaffected() => _reloadedOrder.BillingAddress.Street.Must().BeNull();
      }
   }
}
