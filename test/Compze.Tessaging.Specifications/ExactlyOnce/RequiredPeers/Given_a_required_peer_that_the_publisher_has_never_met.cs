using Compze.Must;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>The Shop requires Billing, which doesn't exist yet, and publishes numbers 1 and 2, with an arrival and a departure among them.</summary>
public class Given_a_required_peer_that_the_publisher_has_never_met : RequiredPeerSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(Billing);
      await PublishAsync(Number(1), Arrival("Ada"), Number(2), Departure("Ada"));
      await AwaitNumberedAsync(Billing);
   }

   public class when_it_is_discovered_subscribing_to_numbers_and_number_3_is_published : Given_a_required_peer_that_the_publisher_has_never_met
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await Billing.StartAsync(Subscriptions.Numbers);
         await DiscoverAsync(Billing);
         await PublishAsync(Number(3));
      }

      [PCT] public async Task it_receives_every_number_in_order_and_nothing_else() => (await Billing.NextHandledAsync(3)).Must().SequenceEqual(["number 1", "number 2", "number 3"]);

      [PCT] public async Task the_outbox_stores_nothing_but_the_last_tevent_it_received()
      {
         await Billing.NextHandledAsync(3);
         await AwaitCleanupLeavingAsync(Billing, "5 received");
         ShopsDatabase.CountRowsByTableSuffix("OutboxTessages").Must().Be(1L);
         ShopsDatabase.CountRowsByTableSuffix("OutboxHeldTevents").Must().Be(0L);
      }
   }

   public class when_the_publisher_has_restarted_and_published_number_3_and_an_arrival : Given_a_required_peer_that_the_publisher_has_never_met
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartShopAsync(Billing);
         await PublishAsync(Number(3), Arrival("Grace"));
      }

      [PCT] public async Task it_receives_once_discovered_every_number_and_every_arrival_in_order()
      {
         await Billing.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals);
         await DiscoverAsync(Billing);
         (await Billing.NextHandledAsync(5)).Must().SequenceEqual(["number 1", "Ada arrived", "number 2", "number 3", "Grace arrived"]);
      }

      public class and_has_restarted_once_more : when_the_publisher_has_restarted_and_published_number_3_and_an_arrival
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await StartShopAsync(Billing);
            await Billing.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals);
            await DiscoverAsync(Billing);
            await PublishAsync(Number(4));
         }

         [PCT] public async Task it_receives_every_number_and_every_arrival_in_order() =>
            (await Billing.NextHandledAsync(6)).Must().SequenceEqual(["number 1", "Ada arrived", "number 2", "number 3", "Grace arrived", "number 4"]);
      }
   }
}
