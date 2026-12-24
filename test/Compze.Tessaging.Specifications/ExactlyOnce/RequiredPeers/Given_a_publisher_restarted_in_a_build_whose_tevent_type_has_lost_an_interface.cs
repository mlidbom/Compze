using Compze.Must;
using Compze.Tessaging.Specifications.Administration.GoneTypes;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>The Shop requires Billing and Shipping, and publishes an <see cref="AnnouncedVisit"/>, which is an arrival, and number 1. In its next build,<br/>
/// what was published as that class is read as a <see cref="RecordedVisit"/>, which is no arrival. Billing subscribes to numbers and arrivals,<br/>
/// and Shipping to numbers alone.</summary>
public class Given_a_publisher_restarted_in_a_build_whose_tevent_type_has_lost_an_interface : RequiredPeerSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(Billing, Shipping);
      await PublishAsync(new AnnouncedVisit { Name = "Ada" }, Number(1));
      await AwaitNumberedAsync(Billing);
      await AwaitNumberedAsync(Shipping);

      await StartShopAsync(MergedTeventMappings.BuildMerged(), Billing, Shipping);
      await Billing.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals);
      await Shipping.StartAsync(Subscriptions.Numbers);
      await DiscoverAsync(Billing, Shipping);
   }

   [PCT] public async Task the_tevent_is_stranded_for_the_peer_that_subscribes_to_the_interface_which_receives_the_rest()
   {
      (await Billing.NextHandledAsync(1)).Must().SequenceEqual(["number 1"]);
      await AwaitCleanupLeavingAsync(Billing, "1 stranded", "2 received");
   }

   [PCT] public async Task the_tevent_is_deleted_for_the_peer_that_never_subscribed_to_it_which_receives_the_rest()
   {
      (await Shipping.NextHandledAsync(1)).Must().SequenceEqual(["number 1"]);
      await AwaitCleanupLeavingAsync(Shipping, "2 received");
   }

   [PCT] public void nothing_is_held_any_more() => ShopsDatabase.CountRowsByTableSuffix("OutboxHeldTevents").Must().Be(0L);
}
