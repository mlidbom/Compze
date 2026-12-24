using Compze.Must;
using Compze.Tessaging.Specifications.Administration.GoneTypes;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>The Shop requires Billing, and publishes number 1, an arrival and number 2. It is then started without the type of the numbers.</summary>
public class Given_a_publisher_restarted_without_the_type_of_tevents_stored_for_a_required_peer_it_has_never_met : RequiredPeerSpecification
{
   RejectedStart _rejectedStart = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(Billing);
      await PublishAsync(Number(1), Arrival("Ada"), Number(2));
      _rejectedStart = await RejectedStart.CatchAsync(() => StartShopAsync(AvailableTypes.Tapi, Billing));
   }

   [PCT] public void the_publisher_does_not_start() => Shop.IsRunning.Must().BeFalse();

   [PCT] public void the_failure_says_how_many_are_stored_for_the_peer_and_that_it_may_not_subscribe_to_them() =>
      _rejectedStart.Message.Must().Contain($"{typeof(NumberedExactlyOnceTevent).FullName}>: 2 to the endpoint {Billing.Id}, of which 2 held until it is discovered, whether or not it subscribes to them{Environment.NewLine}");

   public class when_the_publisher_is_restarted_with_the_type_again : Given_a_publisher_restarted_without_the_type_of_tevents_stored_for_a_required_peer_it_has_never_met
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartShopAsync(Billing);
         await Billing.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals);
         await DiscoverAsync(Billing);
      }

      [PCT] public async Task the_peer_receives_everything_in_order_once_it_is_discovered() => (await Billing.NextHandledAsync(3)).Must().SequenceEqual(["number 1", "Ada arrived", "number 2"]);
   }

   public class when_the_sql_of_the_failure_has_been_executed_and_the_publisher_restarted : Given_a_publisher_restarted_without_the_type_of_tevents_stored_for_a_required_peer_it_has_never_met
   {
      IReadOnlyList<int> _deletedRows = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _deletedRows = _rejectedStart.ExecuteDeletionSql(ShopsDatabase);
         await StartShopAsync(AvailableTypes.Tapi, Billing);
      }

      [PCT] public void the_sql_deleted_what_marked_the_two_tevents_as_held_their_deliveries_and_the_tevents() => _deletedRows.Must().SequenceEqual([2, 2, 2]);

      [PCT] public void the_outbox_still_holds_the_arrival() => ShopsDatabase.CountRowsByTableSuffix("OutboxHeldTevents").Must().Be(1L);

      [PCT] public async Task the_peer_receives_the_arrival_and_what_is_published_since_once_it_is_discovered()
      {
         await Billing.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals);
         await DiscoverAsync(Billing);
         await PublishAsync(Arrival("Grace"));
         (await Billing.NextHandledAsync(2)).Must().SequenceEqual(["Ada arrived", "Grace arrived"]);
      }
   }
}
