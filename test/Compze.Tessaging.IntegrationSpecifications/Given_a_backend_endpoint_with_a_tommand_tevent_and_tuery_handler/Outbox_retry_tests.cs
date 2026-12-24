using Compze.DependencyInjection;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Hosting.Testing;

namespace Compze.Tessaging.IntegrationSpecifications.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

[LongRunning]
public class Outbox_retry_tests : EndpointHostTestBase
{
   [PCT]
   public async Task When_remote_endpoint_is_down_tessages_are_stored_and_delivered_after_endpoint_restarts()
   {
      await BackendEndpoint.SimulateDowntimeAsync();
      await RemoteEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new MyExactlyOnceTommand());

      (await BackendExactlyOnceTommandHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(1))).Must().BeFalse();

      await Host.DisposeWithoutAwaitingTessagesInFlightAsync();
      await StartHostAsync();

      await BackendExactlyOnceTommandHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
   }
}
