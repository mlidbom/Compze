using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Peers;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   public interface ITessageStorage
   {
      ///<summary>The tessage as the outbox saves it and the wire carries it: serialized as it is now, when it is published or sent.</summary>
      TransportTessage.Outgoing CreateWireRepresentation(ITessage tessage, TessageId deduplicationId);

      ///<summary>Persists <paramref name="tessage"/> with one dispatching row per receiver, in the ambient transaction, on the calling<br/>
      /// thread, with no sequence number: <see cref="NumberCommittedTessagesAsync"/> gives the rows theirs once they are committed — see<br/>
      /// <see cref="ITessagingSqlLayer.IOutboxSqlLayer.SaveTessage"/>. Holds it for the peers of <paramref name="heldFor"/>, if given, beside<br/>
      /// those receivers.</summary>
      void SaveTessage(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds, ITessagingSqlLayer.HeldDeliveries? heldFor = null);

      ///<summary>The asynchronous form of <see cref="SaveTessage"/>, for the writes an asynchronous unit of work makes just before it commits.</summary>
      Task SaveTessageAsync(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds, ITessagingSqlLayer.HeldDeliveries? heldFor = null);

      ///<summary>The delivery attempt's declared predecessor — see<br/>
      /// <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync"/>.</summary>
      Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);

      ///<summary>Marks the tessages <paramref name="tessageIds"/> received by <paramref name="receiverId"/>, all in one transaction.</summary>
      Task MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId receiverId);

      ///<summary>Deletes up to <paramref name="maxCount"/> tessages received by <paramref name="receiverId"/> in a separate<br/>
      /// transaction and returns the count. Retains the last received tessage before the first one still to be delivered, or the last<br/>
      /// received tessage of all if none is, and every stranded tessage. See <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetDeletableReceivedTessageIdsAsync"/>.</summary>
      Task<int> DeleteReceivedTessagesExceptRequiredPredecessorsAsync(EndpointId receiverId, int maxCount, CancellationToken cancellationToken);
      ///<summary>Records the stranded tessage at <paramref name="sequenceNumber"/> in the delivery stream to <paramref name="receiverId"/><br/>
      /// as received, as the receiver said it is — see <see cref="ITessagingSqlLayer.IOutboxSqlLayer.TryMarkStrandedTessageAsReceivedAsync"/>.<br/>
      /// Returns false if the outbox has no tessage there, as after someone deleted it. Throws if it has one that isn't stranded.</summary>
      Task<bool> TryMarkStrandedTessageAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);
      Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId receiverId, Exception? exception, CancellationToken cancellationToken);

      ///<summary>Every tessage bound to <paramref name="endpointId"/> and not yet received: the numbered ones, its recovery backlog, in<br/>
      /// the order of their sequence numbers, and those the numbering has yet to number. Stranded tessages are excluded — a stranded<br/>
      /// tessage awaits explicit resolution (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>), never delivery. Tevents held for<br/>
      /// <paramref name="endpointId"/> are excluded too: they aren't bound to it.</summary>
      Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>Marks these undelivered tessages bound to <paramref name="endpointId"/> stranded, stored and visible, but<br/>
      /// excluded from the recovery backlog until explicitly resolved — the fate of every undelivered tessage whose bound<br/>
      /// receiver's shrunk advertisement no longer serves its type.</summary>
      Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Assigns sequence numbers to at most <paramref name="maxCount"/> committed dispatching rows in write order, and always to<br/>
      /// all the rows of a tessage or none: to more rows only when the first tessage alone has more.</summary>
      ///<remarks>Numbering rounds run serially across processes. Each transaction reads its upper bound first, so a unit of<br/>
      /// work that committed before another wrote its rows precedes it in every receiver's stream. One round numbers all the rows of<br/>
      /// a tessage, so its receivers get the tessages they share in the same order.</remarks>
      Task<NumberingRoundResult> NumberCommittedTessagesAsync(int maxCount, CancellationToken cancellationToken);

      ///<summary>Resolves every tevent held for <paramref name="peer"/> by its advertisement, which must be in effect: those it subscribes to<br/>
      /// are bound to it, and the rest are deleted, but for those that it may have subscribed to by the types they were published<br/>
      /// with, which are stranded. Once this has completed, the peer's delivery stream can start.</summary>
      Task ResolveHeldTeventsAsync(KnownPeer peer, CancellationToken cancellationToken);

      ///<summary>Returns how many tevents are held for each peer from before the start.</summary>
      Task<IReadOnlyList<(EndpointId PeerId, long Count)>> StartAsync();
   }
}
