using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class When_cancelling_an_exactly_once_publication : EndpointHostTestBase
{
   [PCT] public async Task a_publication_cancelled_before_it_returns_reaches_neither_observers_nor_remote_handlers()
   {
      using var cancellation = new CancellationTokenSource();
      await cancellation.CancelAsync();
      var cancelled = await InvokingAsync(() => PublishIndependently(cancellation.Token)).Must().ThrowAsync<OperationCanceledException>();
      cancelled.Which.CancellationToken.Must().Be(cancellation.Token);

      await PublishIndependently(CancellationToken.None);
      await MyExactlyOnceTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      await Host.DisposeAsync();
      MyExactlyOnceTeventBackendObserverThreadGate.Passed.Must().Be(1);
      MyExactlyOnceTeventRemoteHandlerThreadGate.Passed.Must().Be(1);
   }

   Task PublishIndependently(CancellationToken cancellationToken) =>
      BackendEndPoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new MyExactlyOnceTevent(), cancellationToken);
}
