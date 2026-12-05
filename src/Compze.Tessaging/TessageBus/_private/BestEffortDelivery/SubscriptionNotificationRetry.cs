using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

static class SubscriptionNotificationRetry
{
   internal static Task DelayAsync(int failures, CancellationToken stopping) =>
      Task.Delay(TimeSpan.FromMilliseconds(100 << Math.Min(failures, 6)), stopping);

   internal static async Task<bool> TryExchangeAsync(IEndpointInformationQueryTransport transport, EndpointAddress address, ITuery<SubscriptionAcknowledgement> request, CancellationToken stopping)
   {
      using var attempt = CancellationTokenSource.CreateLinkedTokenSource(stopping);
      attempt.CancelAfter(TimeSpan.FromSeconds(5));
      try { return (await transport.GetAsync(request, address, attempt.Token).caf()).Accepted; }
      catch(OperationCanceledException) when(!stopping.IsCancellationRequested && attempt.IsCancellationRequested) { return false; }
      catch(PeerExchangeFailedException) { return false; }
   }
}
