using System.Diagnostics;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Xunit;

namespace Compze.Tests.Performance.Internals.Tessaging;

public class Exactly_once_publication_throughput : EndpointHostTestBase
{
   [PCT] public async Task publish_and_handle_one_hundred_tevents_at_the_remote_endpoint()
   {
      const int publications = 100;
      var publisher = BackendEndPoint.ServiceLocator.Resolve<IIndependentTeventPublisher>();
      var token = TestContext.Current.CancellationToken;
      await PublishOne();
      await MyRemoteTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);

      var elapsed = Stopwatch.StartNew();
      for(var index = 0; index < publications; index++) await PublishOne();
      await MyRemoteTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(publications + 1, timeout: WaitTimeout.Seconds(30));
      elapsed.Stop();
      TestContext.Current.TestOutputHelper!.WriteLine($"Exactly-once publications per second: {publications / elapsed.Elapsed.TotalSeconds:F2}");

      Task PublishOne() => publisher.PublishAsync(new MyTaggregateTevent.Created(EntityId.New()), token);
   }
}
