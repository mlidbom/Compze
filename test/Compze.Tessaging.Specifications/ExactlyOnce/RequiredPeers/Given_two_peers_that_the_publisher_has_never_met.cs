using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>The Shop publishes numbers 1 and 2, with an arrival between them, before it discovers Shipping, which subscribes to numbers and<br/>
/// arrivals. Then it publishes number 3. Billing, which subscribes to numbers, comes last.</summary>
public abstract class Given_two_peers_that_the_publisher_has_never_met : RequiredPeerSpecification
{
   protected abstract IReadOnlyList<Peer> RequiredPeers { get; }

   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(RequiredPeers);
      await PublishAsync(Number(1), Arrival("Ada"), Number(2));
      await Shipping.StartAsync(Subscriptions.Numbers | Subscriptions.Arrivals);
      await DiscoverAsync(Shipping);
      await PublishAsync(Number(3));
   }

   async Task DiscoverBillingAsync()
   {
      await Billing.StartAsync(Subscriptions.Numbers);
      await DiscoverAsync(Shipping, Billing);
      await PublishAsync(Number(4));
   }

   public class both_required : Given_two_peers_that_the_publisher_has_never_met
   {
      protected override IReadOnlyList<Peer> RequiredPeers => [Billing, Shipping];

      [PCT] public async Task the_first_to_be_discovered_receives_what_it_subscribes_to_without_waiting_for_the_other() =>
         (await Shipping.NextHandledAsync(4)).Must().SequenceEqual(["number 1", "Ada arrived", "number 2", "number 3"]);

      [PCT] public async Task the_other_receives_what_it_subscribes_to_once_it_is_discovered()
      {
         await DiscoverBillingAsync();
         (await Billing.NextHandledAsync(4)).Must().SequenceEqual(["number 1", "number 2", "number 3", "number 4"]);
      }
   }

   public class only_the_last_to_be_discovered_required : Given_two_peers_that_the_publisher_has_never_met
   {
      protected override IReadOnlyList<Peer> RequiredPeers => [Billing];

      [PCT] public async Task the_first_receives_only_what_is_published_from_its_discovery_on() => (await Shipping.NextHandledAsync(1)).Must().SequenceEqual(["number 3"]);

      [PCT] public async Task the_required_one_receives_what_it_subscribes_to_once_it_is_discovered()
      {
         await DiscoverBillingAsync();
         (await Billing.NextHandledAsync(4)).Must().SequenceEqual(["number 1", "number 2", "number 3", "number 4"]);
      }
   }
}
