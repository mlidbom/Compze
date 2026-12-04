using System.Collections.Concurrent;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>A listener the publisher discovers in place of its subscriber. It forwards to the real listener until the
/// specification drops a particular request or reply, keeping the advertised address for the next exchange.</summary>
abstract class DeliveryRelay(EndpointAddress destination) : IAsyncDisposable
{
   internal enum Exchange { Other, BestEffortTevent, DeliveryStartedOrResumedNotice, ExactlyOnceTevent, ExactlyOnceTommand }
   internal enum At { Request, Reply }
   readonly CancellationTokenSource _stopping = new();
   protected CancellationToken Stopping => _stopping.Token;
   readonly ConcurrentDictionary<(Exchange, At), Interruption> _interruptions = [];
   internal EndpointAddress Destination { get; set; } = destination;
   internal abstract EndpointAddress Address { get; }
   internal static async Task<DeliveryRelay> StartAsync(EndpointAddress destination) =>
      TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.AspNetCore
         ? await HttpDeliveryRelay.StartListeningAsync(destination)
         : new FramedDeliveryRelay(destination);

   internal Interruption Interrupt(Exchange exchange, At at)
   {
      var interruption = new Interruption();
      _interruptions.AddOrUpdate((exchange, at), interruption, (_, _) => throw new InvalidOperationException("An interruption is already pending."));
      return interruption;
   }

   protected async Task<bool> DropAsync(Exchange exchange, At at, CancellationToken stopping)
   {
      if(!_interruptions.TryRemove((exchange, at), out var interruption)) return false;
      using var untilConnectionOrRelayStops = CancellationTokenSource.CreateLinkedTokenSource(stopping, Stopping);
      return await interruption.ShouldDropAsync(untilConnectionOrRelayStops.Token);
   }

   internal sealed class Interruption
   {
      readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly TaskCompletionSource<bool> _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal Task Arrived => _arrived.Task.WaitAsync(BaselineTopology.Patience);
      internal void Drop() => _release.TrySetResult(true);
      internal void Forward() => _release.TrySetResult(false);
      internal async Task<bool> ShouldDropAsync(CancellationToken stopping)
      {
         _arrived.TrySetResult();
         return await _release.Task.WaitAsync(stopping);
      }
   }

   public async ValueTask DisposeAsync()
   {
      await _stopping.CancelAsync();
      try { await StopListeningAsync(); }
      finally { _stopping.Dispose(); }
   }

   protected abstract Task StopListeningAsync();
}
