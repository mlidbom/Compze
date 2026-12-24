using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Peers;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging.InternalSpecifications;

///<summary>A sender's connection to a receiver, with its delivery streams, built as the router builds one, from what the<br/>
/// specification gives it in place of the sender's own: how it posts, and the outbox storage its exactly-once stream uses.</summary>
static class DeliveryStreamConnection
{
   internal static TessagingConnection New(ExactlyOnceEndpoint sender, EndpointAddress address, ITransportMessagePoster poster,
                                           IEndpointInformationQueryTransport discovery, BestEffortTeventQueues queues,
                                           Outbox.ITessageStorage? storage = null, ITessagesInFlightTracker? tracker = null) =>
      new(tracker ?? new NullOpTessagesInFlightTracker(), address, poster, discovery,
          new TessagingConnection.BestEffortDeliveryStream.Factory(queues, sender.ServiceLocator.Resolve<BestEffortAttachments>()),
          storage == null ? null : new TessagingConnection.ExactlyOnceDeliveryStream.Factory(storage, sender.ServiceLocator.Resolve<Outbox.Numbering>(), sender.ServiceLocator.Resolve<Outbox.Cleanup>()), sender.ServiceLocator.Resolve<ITaskRunner>());
}

///<summary>Posts what the delivery streams post as the specification has it: the best-effort tevents one at a time, or the<br/>
/// exactly-once tessages a batch at a time.</summary>
sealed class Posting : ITransportMessagePoster
{
   readonly Func<TransportTessage.Outgoing, EndpointAddress, CancellationToken, Task>? _postBestEffortTevent;
   readonly Func<IReadOnlyList<(TransportTessage.Outgoing Tessage, long PredecessorSequenceNumber)>, EndpointAddress, CancellationToken, Task>? _postExactlyOnceTessages;

   Posting(Func<TransportTessage.Outgoing, EndpointAddress, CancellationToken, Task>? postBestEffortTevent,
           Func<IReadOnlyList<(TransportTessage.Outgoing Tessage, long PredecessorSequenceNumber)>, EndpointAddress, CancellationToken, Task>? postExactlyOnceTessages)
   {
      _postBestEffortTevent = postBestEffortTevent;
      _postExactlyOnceTessages = postExactlyOnceTessages;
   }

   internal static Posting ForBestEffortTevents(Func<TransportTessage.Outgoing, EndpointAddress, CancellationToken, Task> post) => new(post, null);

   internal static Posting ForExactlyOnceTessages(Func<IReadOnlyList<(TransportTessage.Outgoing Tessage, long PredecessorSequenceNumber)>, EndpointAddress, CancellationToken, Task> post) => new(null, post);

   public Task PostAsync(TransportTessage.Outgoing bestEffortTevent, EndpointAddress endPointAddress, CancellationToken cancellationToken) =>
      _postBestEffortTevent._assert().NotNull()(bestEffortTevent, endPointAddress, cancellationToken);

   public Task PostAsync(IReadOnlyList<(TransportTessage.Outgoing Tessage, long PredecessorSequenceNumber)> exactlyOnceTessages, EndpointAddress endPointAddress, CancellationToken cancellationToken) =>
      _postExactlyOnceTessages._assert().NotNull()(exactlyOnceTessages, endPointAddress, cancellationToken);
}

///<summary>The outbox's storage, as the specification has it: what it is given for marking tessages received and for the backlog<br/>
/// a delivery stream loads as it starts, and the outbox's own storage for the rest.</summary>
sealed class OutboxStorage : Outbox.ITessageStorage
{
   readonly Outbox.ITessageStorage _inner;

   ///<param name="inner">The outbox's own storage.</param>
   internal OutboxStorage(Outbox.ITessageStorage inner) => _inner = inner;

   ///<summary>Marks tessages received in place of the outbox's own storage.</summary>
   internal Func<IReadOnlyList<TessageId>, EndpointId, Task>? MarkingAsReceived { get; init; }

   ///<summary>What of the outbox's own backlog a delivery stream loads as it starts.</summary>
   internal Func<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>, IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>>? Backlog { get; init; }

   public Task MarkAsReceivedAsync(IReadOnlyList<TessageId> ids, EndpointId peer) => MarkingAsReceived?.Invoke(ids, peer) ?? _inner.MarkAsReceivedAsync(ids, peer);

   public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId peer, CancellationToken cancellationToken)
   {
      var backlog = await _inner.GetUndeliveredTessagesForEndpointAsync(peer, cancellationToken);
      return Backlog?.Invoke(backlog) ?? backlog;
   }

   public Task<int> DeleteReceivedTessagesExceptRequiredPredecessorsAsync(EndpointId peer, int maxCount, CancellationToken cancellationToken) => _inner.DeleteReceivedTessagesExceptRequiredPredecessorsAsync(peer, maxCount, cancellationToken);
   public Task<bool> TryMarkStrandedTessageAsReceivedAsync(EndpointId peer, long sequence, CancellationToken cancellationToken) => _inner.TryMarkStrandedTessageAsReceivedAsync(peer, sequence, cancellationToken);
   public Task<IReadOnlyList<(EndpointId PeerId, long Count)>> StartAsync() => _inner.StartAsync();
   public Task ResolveHeldTeventsAsync(KnownPeer peer, CancellationToken cancellationToken) => _inner.ResolveHeldTeventsAsync(peer, cancellationToken);
   public TransportTessage.Outgoing CreateWireRepresentation(ITessage tessage, TessageId deduplicationId) => _inner.CreateWireRepresentation(tessage, deduplicationId);
   public void SaveTessage(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> peers, ITessagingSqlLayer.HeldDeliveries? heldFor = null) => _inner.SaveTessage(tessage, peers, heldFor);
   public Task SaveTessageAsync(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> peers, ITessagingSqlLayer.HeldDeliveries? heldFor = null) => _inner.SaveTessageAsync(tessage, peers, heldFor);
   public Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId peer, long sequence, CancellationToken cancellationToken) => _inner.GetDeliveryStreamPredecessorSequenceNumberAsync(peer, sequence, cancellationToken);
   public Task RecordDeliveryFailureAsync(TessageId id, EndpointId peer, Exception? failure, CancellationToken cancellationToken) => _inner.RecordDeliveryFailureAsync(id, peer, failure, cancellationToken);
   public Task StrandUndeliveredTessagesAsync(EndpointId peer, IReadOnlyList<TessageId> ids, CancellationToken cancellationToken) => _inner.StrandUndeliveredTessagesAsync(peer, ids, cancellationToken);
   public Task<Outbox.NumberingRoundResult> NumberCommittedTessagesAsync(int maxCount, CancellationToken cancellationToken) => _inner.NumberCommittedTessagesAsync(maxCount, cancellationToken);
}
