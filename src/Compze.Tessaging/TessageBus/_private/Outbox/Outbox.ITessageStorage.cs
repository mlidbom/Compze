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
      /// thread — see <see cref="ITessagingSqlLayer.IOutboxSqlLayer.SaveTessage"/>. Returns each receiver's assigned sequence number, at<br/>
      /// which the tessage is delivered on that receiver's exactly-once stream.</summary>
      IReadOnlyDictionary<EndpointId, long> SaveTessage(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds);

      ///<summary>The asynchronous form of <see cref="SaveTessage"/>, for the writes an asynchronous unit of work makes just before it commits.</summary>
      Task<IReadOnlyDictionary<EndpointId, long>> SaveTessageAsync(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds);

      ///<summary>The delivery attempt's declared predecessor — see<br/>
      /// <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync"/>.</summary>
      Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);
      Task MarkAsReceivedAsync(TessageId tessageId, EndpointId receiverId);

      ///<summary>Marks the tessages <paramref name="tessageIds"/> received by <paramref name="receiverId"/>, all in one transaction.</summary>
      Task MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId receiverId);
      ///<summary>Records the stranded tessage at <paramref name="sequenceNumber"/> in the delivery stream to <paramref name="receiverId"/><br/>
      /// as received, as the receiver said it is — see <see cref="ITessagingSqlLayer.IOutboxSqlLayer.RecordTheStrandedTessageAtAsReceivedAsync"/>.<br/>
      /// Throws if no stranded tessage is there: this endpoint's record of the stream and the receiver's then disagree.</summary>
      Task RecordTheStrandedTessageAtAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken);
      Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId receiverId, Exception? exception, CancellationToken cancellationToken);

      ///<summary>The endpoint's recovery backlog: every tessage bound to it and not yet received, in send order. Stranded<br/>
      /// tessages are excluded — a stranded tessage awaits explicit resolution<br/>
      /// (see <c>src/Compze.Tessaging/dev_docs/WIP/peer-administration.md</c>), never delivery.</summary>
      Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken);

      ///<summary>Marks these undelivered tessages bound to <paramref name="endpointId"/> stranded: kept and visible, but<br/>
      /// excluded from the recovery backlog until explicitly resolved — the fate of every undelivered tessage whose bound<br/>
      /// receiver's shrunk advertisement no longer serves its type.</summary>
      Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken);

      ///<summary>The outbox's numbering, in one transaction: gives the committed rows that have no sequence number theirs in their<br/>
      /// receivers' streams, in the order they were written, up to a bound read first, at most <paramref name="most"/>. Answers the<br/>
      /// rows it numbered, in that order.</summary>
      //wip: the numbering of the counter-lock study, src/Compze.Tessaging/dev_docs/WIP/taking-a-pairs-sequence-from-its-committed-rows.md
      //   on its branch. A prototype, not for main.
      Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>> NumberTheCommittedAsync(int most, CancellationToken cancellationToken);

      ///<summary>The numbering, in the ambient transaction, a unit of work's, which has written its rows: done only if no other transaction<br/>
      /// holds the numbering's lock, which it then holds through its commit, and null otherwise. It never waits for the lock.</summary>
      Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> TryNumberInTheUnitOfWorkAsync(int most, CancellationToken cancellationToken);

      ///<summary>In one command, in the ambient transaction, an asynchronous unit of work's, just before it commits: persists <paramref name="tessages"/><br/>
      /// with no sequence numbers, and numbers them, and the committed rows before them, if no other transaction is numbering. Null if<br/>
      /// one was: the next round numbers them.</summary>
      Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> SaveAndTryToNumberAsync(IReadOnlyList<(TransportTessage.OutGoing Tessage, IReadOnlyList<EndpointId> Receivers)> tessages, int most);

      Task StartAsync();
   }
}
