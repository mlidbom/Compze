using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Peers;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

namespace Compze.Tessaging.IntegrationSpecifications.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

///<summary>Exactly-once tevent fan-out chooses its receivers from the peer registry's known peers, never from who happens<br/>
/// to be connected (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>): a subscribing peer that is down at publish time — a<br/>
/// routine rolling restart suffices — must still receive every tevent published in its absence when it returns.</summary>
[LongRunning]
public class Tevent_delivery_to_peers_that_are_down_tests : EndpointHostTestBase
{
   [PCT] public async Task A_tevent_published_while_a_known_subscriber_is_down_is_delivered_when_the_subscriber_returns()
   {
      //The Backend discovered the Remote endpoint when the host started; rebuild the host without Remote: the subscriber is now down.
      await Host.DisposeAsync();
      await StartBackendOnlyHostAsync();

      //The Backend's peer registry loaded Remote and its subscriptions from the Backend's database.
      BackendKnownPeers.Peers.Select(peer => peer.Id).Must().Contain(RemoteEndpointDeclaration.Id);

      //Publishes IMyPaymentTevent.Received - which Remote subscribes to - exactly-once, while Remote is down.
      await Navigator.PostAsync(MyReceivePaymentTommand.Create());

      await Host.DisposeWithoutAwaitingTessagesInFlightAsync(); //The tevent is undelivered: waiting for no tessages in flight would wait for Remote's return.
      await StartHostAsync();

      await MyExactlyOnceTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
   }

   IKnownPeers BackendKnownPeers => BackendEndpoint.ServiceLocator.Resolve<IKnownPeers>();
}
