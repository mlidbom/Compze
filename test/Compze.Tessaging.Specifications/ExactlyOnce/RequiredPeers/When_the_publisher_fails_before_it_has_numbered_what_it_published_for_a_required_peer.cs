using Compze.Must;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>The Shop requires Billing, which it has never met, and publishes number 1, an arrival and number 2 in one unit of work. That commits, and<br/>
/// the Shop's database fails as the outbox gives the tevents their numbers in the delivery stream to Billing.</summary>
public class When_the_publisher_fails_before_it_has_numbered_what_it_published_for_a_required_peer : RequiredPeerSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(Billing);
      await StopOnDatabaseFailureAsync(sql => sql.Contains("SET LastAssignedSequenceNumber = @LastAssigned", StringComparison.Ordinal), () => PublishInOneUnitOfWorkAsync(Number(1), Arrival("Ada"), Number(2)));
   }

   [PCT] public void the_outbox_stores_the_tevents_without_numbers() => ShopsDatabase.ReadDeliveriesTo(Billing.Id).Must().SequenceEqual([" waiting", " waiting", " waiting"]);

   public class and_is_restarted_and_discovers_the_peer : When_the_publisher_fails_before_it_has_numbered_what_it_published_for_a_required_peer
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartShopAsync(Billing);
         await Billing.StartAsync(Subscriptions.Numbers);
         await DiscoverAsync(Billing);
         await PublishAsync(Number(3));
      }

      [PCT] public async Task the_peer_receives_every_number_in_order_and_nothing_else() => (await Billing.NextHandledAsync(3)).Must().SequenceEqual(["number 1", "number 2", "number 3"]);
   }

   public class and_is_restarted_in_a_build_that_no_longer_requires_the_peer_and_discovers_it : When_the_publisher_fails_before_it_has_numbered_what_it_published_for_a_required_peer
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartShopAsync();
         await Billing.StartAsync(Subscriptions.Numbers);
         await DiscoverAsync(Billing);
         await PublishAsync(Number(3));
      }

      [PCT] public async Task the_peer_receives_every_number_in_order_and_nothing_else() => (await Billing.NextHandledAsync(3)).Must().SequenceEqual(["number 1", "number 2", "number 3"]);
      [PCT] public void nothing_is_held_any_more() => ShopsDatabase.CountRowsByTableSuffix("OutboxHeldTevents").Must().Be(0L);
   }
}
