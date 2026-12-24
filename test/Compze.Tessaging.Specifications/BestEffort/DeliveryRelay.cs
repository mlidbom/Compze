using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>A listener the publisher discovers in place of its subscriber. It forwards to the real listener until the
/// specification drops a particular request or reply, preserving the advertised address for the next exchange.</summary>
abstract class DeliveryRelay(EndpointAddress destination) : IAsyncDisposable
{
   internal enum Exchange { Other, Advertisement, BestEffortTevent, DeliveryStartedOrResumedNotice, SubscriberConfirmation, ExactlyOnceTessages }
   internal enum At { Request, Reply }
   readonly CancellationTokenSource _stopping = new();
   protected CancellationToken Stopping => _stopping.Token;
   readonly ConcurrentDictionary<(Exchange, At), Interruption> _interruptions = [];
   internal bool ServeLegacyAdvertisement { get; init; }
   int _legacyAdvertisements;
   internal int LegacyAdvertisements => Volatile.Read(ref _legacyAdvertisements);
   int _notificationExchanges;
   internal int NotificationExchanges => Volatile.Read(ref _notificationExchanges);
   internal EndpointAddress Destination { get; set; } = destination;

   ///<summary>An exactly-once tessage's delivery that the relay forwarded: which tessage, and its position in the sender's<br/>
   /// delivery stream as the request declared it.</summary>
   internal sealed class ExactlyOnceDelivery(Guid tessageId, long sequenceNumber, long declaredPredecessor)
   {
      internal Guid TessageId { get; } = tessageId;
      internal long SequenceNumber { get; } = sequenceNumber;
      internal long DeclaredPredecessor { get; } = declaredPredecessor;
   }

   readonly ConcurrentQueue<ExactlyOnceDelivery> _exactlyOnceDeliveries = new();

   ///<summary>The exactly-once tessages' deliveries the relay forwarded, in the order it forwarded them.</summary>
   internal IReadOnlyList<ExactlyOnceDelivery> ExactlyOnceDeliveries => [.._exactlyOnceDeliveries];

   protected void Forwarding(ExactlyOnceDelivery delivery) => _exactlyOnceDeliveries.Enqueue(delivery);
   internal abstract EndpointAddress Address { get; }
   internal static Task<DeliveryRelay> StartAsync(EndpointAddress destination, bool serveLegacyAdvertisement = false) =>
      Task.FromResult<DeliveryRelay>(new FramedDeliveryRelay(destination) { ServeLegacyAdvertisement = serveLegacyAdvertisement });

   protected static Exchange DiscoveryQuery(string wireType) =>
      wireType.Contains("e441c4e2-cc09-4331-9dd9-c9790e72987a", StringComparison.OrdinalIgnoreCase) ? Exchange.Advertisement
      : wireType.Contains("d25a885a-b70e-48f8-92a5-26a959890986", StringComparison.OrdinalIgnoreCase) ? Exchange.DeliveryStartedOrResumedNotice
      : wireType.Contains("d50306ec-267e-4af3-bb13-579fab51bfc9", StringComparison.OrdinalIgnoreCase) ? Exchange.SubscriberConfirmation
      : Exchange.Other;

   protected string LegacyAdvertisement(string json)
   {
      var advertisement = JsonNode.Parse(json)!.AsObject();
      Xunit.Assert.NotNull(advertisement["SubscriptionNotifications"]);
      var legacy = new JsonObject
      {
         ["Name"] = advertisement["Name"]!.DeepClone(),
         ["Id"] = advertisement["Id"]!.DeepClone(),
         ["HandledTessageTypes"] = advertisement["HandledTessageTypes"]!.DeepClone()
      };
      Interlocked.Increment(ref _legacyAdvertisements);
      return legacy.ToJsonString();
   }

   internal Interruption Interrupt(Exchange exchange, At at)
   {
      var interruption = new Interruption();
      _interruptions.AddOrUpdate((exchange, at), interruption, (_, _) => throw new InvalidOperationException("An interruption is already pending."));
      return interruption;
   }

   ///<param name="exchange">What the relay is to forward.</param>
   ///<param name="at">Whether it is to forward the exchange's request or its reply.</param>
   ///<param name="stopping">Cancelled when the connection is to end, as it is when the relay stops.</param>
   protected async Task<bool> DropAsync(Exchange exchange, At at, CancellationToken stopping)
   {
      if(at == At.Request && exchange is Exchange.DeliveryStartedOrResumedNotice or Exchange.SubscriberConfirmation)
         Interlocked.Increment(ref _notificationExchanges);
      return _interruptions.TryRemove((exchange, at), out var interruption) && await interruption.ShouldDropAsync(stopping);
   }

   internal sealed class Interruption
   {
      readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly TaskCompletionSource<bool> _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal Task Arrived => _arrived.Task.WaitAsync(BaselineTopology.WaitTimeout);
      internal void Drop() => _release.TrySetResult(true);
      internal void Forward() => _release.TrySetResult(false);
      internal async Task<bool> ShouldDropAsync(CancellationToken stopping)
      {
         _arrived.TrySetResult();
         return await _release.Task.WaitAsync(stopping);
      }
   }

   ///<summary>While set, the destination can't be reached through the relay. See <see cref="Block"/>.</summary>
   volatile Blockade? _blockade;
   volatile CancellationTokenSource _connectionsEnding = new();
   readonly List<CancellationTokenSource> _endedConnections = [];
   protected CancellationToken ConnectionsEnding => _connectionsEnding.Token;

   ///<summary>Makes the destination unreachable through the relay, until <see cref="Unblock"/>: ends every connection through it, and forwards<br/>
   /// nothing over a new one, which it holds until <see cref="Blockade.EndConnections"/> and then ends.</summary>
   internal Blockade Block()
   {
      var blockade = new Blockade();
      _blockade = blockade;
      _connectionsEnding.Cancel();
      return blockade;
   }

   internal void Unblock()
   {
      _endedConnections.Add(_connectionsEnding); //Disposed with the relay: a connection just accepted may be about to read its token.
      _connectionsEnding = new CancellationTokenSource();
      _blockade = null;
   }

   ///<summary>Whether the relay is blocked. If so, returns once a new connection is to end.</summary>
   protected async Task<bool> AwaitEndOfBlockedConnectionAsync(CancellationToken stopping)
   {
      if(_blockade is not {} blockade) return false;
      await blockade.HoldConnectionAsync(stopping);
      return true;
   }

   internal sealed class Blockade
   {
      readonly TaskCompletionSource _connectionHeld = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly TaskCompletionSource _connectionsEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);

      ///<summary>Completes when the relay holds a new connection.</summary>
      internal Task ConnectionHeld => _connectionHeld.Task.WaitAsync(BaselineTopology.WaitTimeout);
      internal void EndConnections() => _connectionsEnded.TrySetResult();

      internal async Task HoldConnectionAsync(CancellationToken stopping)
      {
         _connectionHeld.TrySetResult();
         await _connectionsEnded.Task.WaitAsync(stopping);
      }
   }

   public async ValueTask DisposeAsync()
   {
      await _stopping.CancelAsync();
      try { await StopListeningAsync(); }
      finally
      {
         _stopping.Dispose();
         _connectionsEnding.Dispose();
         foreach(var ended in _endedConnections) ended.Dispose();
      }
   }

   protected abstract Task StopListeningAsync();
}
