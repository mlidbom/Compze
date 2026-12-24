using Compze.Must;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>Billing, which subscribes to numbers, receives number 1. Then it's down, and the Shop, which requires it, restarts and publishes an<br/>
/// arrival, number 2 and a departure, sends it tommand 3, and publishes another arrival.</summary>
public class Given_a_required_peer_that_returns_after_the_publisher_restarted : RequiredPeerSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(Billing);
      await Billing.StartAsync(Subscriptions.Numbers);
      await DiscoverAsync(Billing);
      await PublishAsync(Number(1));
      (await Billing.NextHandledAsync(1)).Must().SequenceEqual(["number 1"]);
      await AwaitCleanupLeavingAsync(Billing, "1 received");

      await Billing.StopAsync();
      await StartShopAsync(Billing);
      await PublishAsync(Arrival("Ada"), Number(2), Departure("Ada"));
      await SendAsync(new NumberedExactlyOnceTommand(3));
      await PublishAsync(Arrival("Grace"));
      await AwaitNumberedAsync(Billing);
   }

   public class in_a_new_build_that_subscribes_to_arrivals_too : Given_a_required_peer_that_returns_after_the_publisher_restarted
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await Billing.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals);
         await DiscoverAsync(Billing);
      }

      [PCT] public async Task it_receives_everything_but_the_departure_in_order_with_the_tommand_in_its_place() =>
         (await Billing.NextHandledAsync(4)).Must().SequenceEqual(["Ada arrived", "number 2", "tommand 3", "Grace arrived"]);

      [PCT] public async Task the_outbox_stores_nothing_but_the_last_tevent_it_received()
      {
         await Billing.NextHandledAsync(4);
         await AwaitCleanupLeavingAsync(Billing, "6 received");
         ShopsDatabase.CountRowsByTableSuffix("OutboxTessages").Must().Be(1L);
         ShopsDatabase.CountRowsByTableSuffix("OutboxHeldTevents").Must().Be(0L);
      }

      ///<summary>From its discovery until the Shop restarts, what is stored for Billing is decided at publication.</summary>
      public class and_is_down_as_the_shop_publishes_and_then_returns_in_a_build_that_subscribes_to_departures_too : in_a_new_build_that_subscribes_to_arrivals_too
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await Billing.NextHandledAsync(4);
            await DiscoverAsync();
            await Billing.StopAsync();
            await PublishAsync(Departure("Grace"), Number(4));

            await Billing.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals | Subscriptions.Departures);
            await DiscoverAsync(Billing);
            await PublishAsync(Departure("Hedy"));
         }

         [PCT] public async Task it_receives_what_it_subscribed_to_when_it_was_published() => (await Billing.NextHandledAsync(2)).Must().SequenceEqual(["number 4", "Hedy left"]);
      }
   }

   public class in_a_new_build_that_subscribes_to_arrivals_instead : Given_a_required_peer_that_returns_after_the_publisher_restarted
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await Billing.StartAsync(Subscriptions.Arrivals);
         await DiscoverAsync(Billing);
      }

      [PCT] public async Task it_receives_the_arrivals_and_the_tommand_in_order() => (await Billing.NextHandledAsync(3)).Must().SequenceEqual(["Ada arrived", "tommand 3", "Grace arrived"]);

      [PCT] public async Task the_number_which_was_stored_for_the_subscription_it_had_is_stranded()
      {
         await Billing.NextHandledAsync(3);
         await AwaitCleanupLeavingAsync(Billing, "3 stranded", "6 received");
      }
   }
}
