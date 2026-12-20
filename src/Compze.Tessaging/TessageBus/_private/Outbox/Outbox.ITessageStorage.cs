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
      TransportTessage.OutGoing TheWireRepresentationOf(ITessage tessage, TessageId dedupId);

      ///<summary>Persists <paramref name="tessage"/> with one dispatching row per receiver, in the ambient transaction, on the calling<br/>
      /// thread, with no sequence number: <see cref="NumberTheCommittedAsync"/> gives the rows theirs once they are committed — see<br/>
      /// <see cref="ITessagingSqlLayer.IOutboxSqlLayer.SaveTessage"/>.</summary>
      void SaveTessage(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds);

      ///<summary>The asynchronous form of <see cref="SaveTessage"/>, for the writes an asynchronous unit of work makes just before it commits.</summary>
      Task SaveTessageAsync(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds);

      ///<summary>The delivery attempt's declared predecessor — see<br/>
      /// <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync"/>.</summary>
      Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);

      ///<summary>Marks the tessages <paramref name="tessageIds"/> received by <paramref name="receiverId"/>, all in one transaction.</summary>
      Task MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId receiverId);

      ///<summary>Deletes at most <paramref name="most"/> of the tessages received by <paramref name="receiverId"/> that no delivery's<br/>
      /// declared predecessor can need any more, and answers how many, in a transaction of its own. So the outbox keeps what it still<br/>
      /// owes, and of each receiver the one received tessage the next declared predecessor may be: see<br/>
      /// <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetTheReceivedTessagesNoPredecessorNeedsAsync"/>.</summary>
      Task<int> ForgetWhatNoPredecessorNeedsAsync(EndpointId receiverId, int most, CancellationToken cancellationToken);
      ///<summary>Records the stranded tessage at <paramref name="sequenceNumber"/> in the delivery stream to <paramref name="receiverId"/><br/>
      /// as received, as the receiver said it is — see <see cref="ITessagingSqlLayer.IOutboxSqlLayer.RecordTheStrandedTessageAtAsReceivedAsync"/>.<br/>
      /// Throws if no stranded tessage is there: this endpoint's record of the stream and the receiver's then disagree.</summary>
      Task RecordTheStrandedTessageAtAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);
      Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId receiverId, Exception? exception, CancellationToken cancellationToken);

      ///<summary>Every tessage bound to <paramref name="endpointId"/> and not yet received: the numbered ones, its recovery backlog, in<br/>
      /// the order of their sequence numbers, and those the numbering has yet to number. Stranded tessages are excluded — a stranded<br/>
      /// tessage awaits explicit resolution (see <c>src/Compze.Tessaging/dev_docs/WIP/peer-administration.md</c>), never delivery.</summary>
      Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>Marks these undelivered tessages bound to <paramref name="endpointId"/> stranded: kept and visible, but<br/>
      /// excluded from the recovery backlog until explicitly resolved — the fate of every undelivered tessage whose bound<br/>
      /// receiver's shrunk advertisement no longer serves its type.</summary>
      Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>One round of the outbox's numbering, in a transaction of its own: gives at most <paramref name="most"/> of the committed<br/>
      /// dispatching rows that have no sequence number theirs in their receivers' delivery streams, in the order the rows were<br/>
      /// written. Answers each tessage it numbered as the wire carries it, at its sequence number, with its receiver.</summary>
      ///<remarks>The rounds of all the endpoint's processes run one at a time, and each takes the rows written up to a bound it reads<br/>
      /// first: a unit of work that committed before another wrote its rows is numbered before it, in every receiver's stream.</remarks>
      Task<IReadOnlyList<(EndpointId ReceiverId, TransportTessage.OutGoing Tessage)>> NumberTheCommittedAsync(int most, CancellationToken cancellationToken);

      Task StartAsync();
   }
}
