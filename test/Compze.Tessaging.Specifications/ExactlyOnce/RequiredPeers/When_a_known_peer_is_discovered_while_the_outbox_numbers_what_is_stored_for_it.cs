using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>The Shop knows Billing from before its last start, and number 1 waits for it. The Shop publishes number 2, and the outbox's numbering<br/>
/// round gives it its place in the delivery stream to Billing. Before the round commits, the Shop discovers Billing.</summary>
public abstract class When_a_known_peer_is_discovered_while_the_outbox_numbers_what_is_stored_for_it : RequiredPeerSpecification
{
   static readonly TimeSpan BlockedTimeout = TimeSpan.FromSeconds(30);

   protected abstract IReadOnlyList<Peer> RequiredPeers { get; }

   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(RequiredPeers);
      await Billing.StartAsync(Subscriptions.Numbers);
      await DiscoverAsync(Billing);
      await DiscoverAsync();
      await Billing.StopAsync();
      await PublishAsync(Number(1));
      await AwaitNumberedAsync(Billing);
      await StartShopAsync(RequiredPeers);
      await Billing.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals);
   }

   ///<summary>Holds the next numbering round once it has read what it numbers, and looked up whom it is for, until the blocker is disposed.</summary>
   Task<ServerDatabaseCommandBlocker> HoldNextNumberingRoundAsync() =>
      ServerDatabaseCommandBlocker.HoldAsync(ShopsDatabase, sql => sql.Contains("SET LastAssignedSequenceNumber = @LastAssigned", StringComparison.Ordinal));

   ///<summary>Nothing is held for Billing, so nothing keeps its delivery stream from starting, and from loading what waits, while the round runs.</summary>
   public class in_an_endpoint_that_requires_nobody : When_a_known_peer_is_discovered_while_the_outbox_numbers_what_is_stored_for_it
   {
      protected override IReadOnlyList<Peer> RequiredPeers => [];

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await using var round = await HoldNextNumberingRoundAsync();
         await PublishAsync(Number(2));
         await round.AwaitBlockedAsync(BlockedTimeout);
         await DiscoverAsync(Billing);
         (await Billing.NextHandledAsync(1)).Must().SequenceEqual(["number 1"]); //So the stream has loaded what waits. Number 2 had no number then.
      }

      [PCT] public async Task the_peer_receives_what_the_round_numbered_and_what_is_published_since()
      {
         await PublishAsync(Number(3));
         (await Billing.NextHandledAsync(2)).Must().SequenceEqual(["number 2", "number 3"]);
      }
   }

   ///<summary>The unit of work also publishes an arrival, which Billing's earlier build didn't subscribe to. So it is held, and what decides<br/>
   /// on it waits for the round.</summary>
   public class in_an_endpoint_that_requires_the_peer_and_holds_a_tevent_for_it : When_a_known_peer_is_discovered_while_the_outbox_numbers_what_is_stored_for_it
   {
      protected override IReadOnlyList<Peer> RequiredPeers => [Billing];

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await using(var round = await HoldNextNumberingRoundAsync())
         {
            await PublishInOneUnitOfWorkAsync(Number(2), Arrival("Ada"));
            await round.AwaitBlockedAsync(BlockedTimeout);
            Announce(Billing);
            await ShopsDatabase.AwaitLockWaitersAsync(TestEnv.SqlLayer == SqlLayer.MySql ? 1 : 2, BlockedTimeout); //MySQL doesn't list the round, which waits for a lock of another kind.
         }
         await DiscoverAsync(Billing);
      }

      [PCT] public async Task the_peer_receives_everything_in_order()
      {
         await PublishAsync(Number(3));
         (await Billing.NextHandledAsync(4)).Must().SequenceEqual(["number 1", "number 2", "Ada arrived", "number 3"]);
      }
   }
}
