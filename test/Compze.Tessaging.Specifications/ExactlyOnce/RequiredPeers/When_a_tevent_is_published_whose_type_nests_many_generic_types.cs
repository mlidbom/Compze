using Compze.Must;
using Compze.Tessaging.Specifications.Administration.GoneTypes;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

using Luggage = Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, List<Library.Book>[]>>>>>>;

///<summary>The Shop publishes the arrival of a guest with luggage, a tevent whose type names more than twenty types.</summary>
public class When_a_tevent_is_published_whose_type_nests_many_generic_types : RequiredPeerSpecification
{
   static GuestArrivedWith<Luggage> ArrivalWithLuggage(string name) => new() { Name = name, Luggage = [] };

   [PCT] public async Task a_known_peer_that_the_publisher_does_not_require_receives_it()
   {
      await StartShopAsync();
      await Billing.StartAsync(Subscriptions.Arrivals);
      await DiscoverAsync(Billing);
      await PublishAsync(ArrivalWithLuggage("Ada"));
      (await Billing.NextHandledAsync(1)).Must().SequenceEqual(["Ada arrived"]);
   }

   [PCT] public async Task a_required_peer_that_the_publisher_had_never_met_receives_it()
   {
      await StartShopAsync(Billing);
      await PublishAsync(ArrivalWithLuggage("Ada"));
      await Billing.StartAsync(Subscriptions.Arrivals);
      await DiscoverAsync(Billing);
      (await Billing.NextHandledAsync(1)).Must().SequenceEqual(["Ada arrived"]);
   }
}
