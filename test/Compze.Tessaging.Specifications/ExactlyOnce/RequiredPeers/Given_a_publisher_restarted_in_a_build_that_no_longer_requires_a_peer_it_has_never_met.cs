using Compze.Must;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>The Shop requires Billing, and publishes number 1, an arrival and number 2. Its next build requires nobody, and publishes number 3. Then<br/>
/// it discovers Billing, which subscribes to numbers, and publishes number 4.</summary>
public class Given_a_publisher_restarted_in_a_build_that_no_longer_requires_a_peer_it_has_never_met : RequiredPeerSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(Billing);
      await PublishAsync(Number(1), Arrival("Ada"), Number(2));
      await AwaitNumberedAsync(Billing);

      await StartShopAsync();
      await PublishAsync(Number(3));
      await Billing.StartAsync(Subscriptions.Numbers);
      await DiscoverAsync(Billing);
      await PublishAsync(Number(4));
   }

   [PCT] public async Task the_peer_receives_what_the_first_build_stored_for_it_and_what_is_published_from_its_discovery_on() =>
      (await Billing.NextHandledAsync(3)).Must().SequenceEqual(["number 1", "number 2", "number 4"]);

   [PCT] public async Task the_outbox_stores_nothing_but_the_last_tevent_it_received()
   {
      await Billing.NextHandledAsync(3);
      await AwaitCleanupLeavingAsync(Billing, "4 received");
      ShopsDatabase.CountRowsByTableSuffix("OutboxTessages").Must().Be(1L);
      ShopsDatabase.CountRowsByTableSuffix("OutboxHeldTevents").Must().Be(0L);
   }
}
