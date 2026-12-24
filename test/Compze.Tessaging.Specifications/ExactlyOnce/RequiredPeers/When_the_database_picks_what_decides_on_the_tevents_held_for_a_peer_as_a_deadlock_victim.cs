using Compze.Must;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>The Shop requires Billing, which it has never met, and publishes number 1, an arrival and number 2. It discovers Billing, which subscribes<br/>
/// to numbers, and its database rolls back the transaction that decides which tevents to deliver, as a deadlock victim.</summary>
public class When_the_database_picks_what_decides_on_the_tevents_held_for_a_peer_as_a_deadlock_victim : RequiredPeerSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(Billing);
      await PublishAsync(Number(1), Arrival("Ada"), Number(2));
      await Billing.StartAsync(Subscriptions.Numbers);
      using var deadlock = await InjectedDatabaseCommandFailure.InjectDeadlockOnNextCommandAsync(ShopsDatabase, sql => sql.Contains("DELETE", StringComparison.Ordinal) && sql.Contains("OutboxHeldTevents", StringComparison.Ordinal));
      await DiscoverAsync(Billing);
      deadlock.Retried.IsCompletedSuccessfully.Must().BeTrue();
   }

   [PCT] public async Task the_transaction_is_retried_and_the_peer_receives_the_numbers_in_order_and_nothing_else()
   {
      await PublishAsync(Number(3));
      (await Billing.NextHandledAsync(3)).Must().SequenceEqual(["number 1", "number 2", "number 3"]);
   }
}
