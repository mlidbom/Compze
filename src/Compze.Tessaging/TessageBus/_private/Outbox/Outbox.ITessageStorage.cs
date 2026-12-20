using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   public interface ITessageStorage
   {
      ///<summary>The tessage as the outbox saves it and the wire carries it: serialized as it is now, when it is published or sent.</summary>
      TransportTessage.OutGoing CreateWireRepresentation(ITessage tessage, TessageId deduplicationId);

      ///<summary>Persists <paramref name="tessage"/> with one dispatching row per receiver, in the ambient transaction, on the calling<br/>
      /// thread, with no sequence number: <see cref="NumberCommittedTessagesAsync"/> gives the rows theirs once they are committed — see<br/>
      /// <see cref="ITessagingSqlLayer.IOutboxSqlLayer.SaveTessage"/>.</summary>
      void SaveTessage(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds);

      ///<summary>The asynchronous form of <see cref="SaveTessage"/>, for the writes an asynchronous unit of work makes just before it commits.</summary>
      Task SaveTessageAsync(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds);

      ///<summary>The delivery attempt's declared predecessor — see<br/>
      /// <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync"/>.</summary>
      Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);

      ///<summary>Marks the tessages <paramref name="tessageIds"/> received by <paramref name="receiverId"/>, all in one transaction.</summary>
      Task MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId receiverId);

      ///<summary>Deletes up to <paramref name="maxCount"/> tessages received by <paramref name="receiverId"/> in a separate<br/>
      /// transaction and returns the count. Retains the last received tessage before the first unreceived one, or the last<br/>
      /// received tessage if all have arrived. See <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetTheReceivedTessagesNoPredecessorNeedsAsync"/>.</summary>
      Task<int> DeleteReceivedTessagesExceptRequiredPredecessorsAsync(EndpointId receiverId, int maxCount, CancellationToken cancellationToken);
      ///<summary>Records the stranded tessage at <paramref name="sequenceNumber"/> in the delivery stream to <paramref name="receiverId"/><br/>
      /// as received, as the receiver said it is — see <see cref="ITessagingSqlLayer.IOutboxSqlLayer.RecordTheStrandedTessageAtAsReceivedAsync"/>.<br/>
      /// Throws if no stranded tessage is there: this endpoint's record of the stream and the receiver's then disagree.</summary>
      Task MarkStrandedTessageAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);
      Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId receiverId, Exception? exception, CancellationToken cancellationToken);

      ///<summary>Every tessage bound to <paramref name="endpointId"/> and not yet received: the numbered ones, its recovery backlog, in<br/>
      /// the order of their sequence numbers, and those the numbering has yet to number. Stranded tessages are excluded — a stranded<br/>
      /// tessage awaits explicit resolution (see <c>src/Compze.Tessaging/dev_docs/WIP/peer-administration.md</c>), never delivery.</summary>
      Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>Marks these undelivered tessages bound to <paramref name="endpointId"/> stranded, stored and visible, but<br/>
      /// excluded from the recovery backlog until explicitly resolved — the fate of every undelivered tessage whose bound<br/>
      /// receiver's shrunk advertisement no longer serves its type.</summary>
      Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>Assigns sequence numbers to at most <paramref name="maxCount"/> committed dispatching rows in write order.<br/>
      /// Returns each numbered tessage in wire format with its receiver.</summary>
      ///<remarks>Numbering rounds run serially across processes. Each transaction reads its upper bound first, so a unit of<br/>
      /// work that committed before another wrote its rows precedes it in every receiver's stream.</remarks>
      Task<IReadOnlyList<(EndpointId ReceiverId, TransportTessage.OutGoing Tessage)>> NumberCommittedTessagesAsync(int maxCount, CancellationToken cancellationToken);

      Task StartAsync();
   }
}
