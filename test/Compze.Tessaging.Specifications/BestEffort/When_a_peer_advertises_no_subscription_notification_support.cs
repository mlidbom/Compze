using Compze.Must;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tessaging.Specifications.BestEffort;

public class When_a_peer_advertises_no_subscription_notification_support
{
   [PCT] public async Task ordinary_calls_and_tevents_cross_without_a_false_start_or_new_control_requests()
   {
      await using var topology = new BaselineTopology();
      await topology.Sending.StartAsync();
      await topology.Receiving.StartAsync();
      await using var publisher = await DeliveryRelay.StartAsync(topology.Sending.Address!, serveLegacyAdvertisement: true);
      await using var subscriber = await DeliveryRelay.StartAsync(topology.Receiving.Address!, serveLegacyAdvertisement: true);

      await topology.SubscriberDiscovery.DiscoverAsync(topology.Receiving, new ControlledEndpointDiscovery.Peer(topology.Sending, typeof(TheAnswerTuery), publisher.Address));
      await topology.ConnectPublisherAsync(subscriber.Address);
      await topology.PublishAsync(41);
      (await topology.NextTeventAsync()).Must().Be(41);
      (await topology.ReadPublisherAsync()).Must().Be(41);

      topology.Reads.TryRead(out _).Must().BeFalse();
      topology.OtherRegistration.Task.IsCompleted.Must().BeFalse();
      await topology.Receiving.StopAsync();
      await topology.Sending.StopAsync();
      publisher.LegacyAdvertisements.Must().BeGreaterThan(0);
      subscriber.LegacyAdvertisements.Must().BeGreaterThan(0);
      publisher.NotificationExchanges.Must().Be(0);
      subscriber.NotificationExchanges.Must().Be(0);
   }
}
