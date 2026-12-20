using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine._private;
using Compze.Threading;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.TessagesInFlight;

namespace Compze.Tessaging._internal.TessagesInFlight;

///<summary>Tracks delivery, handling and queued tevent observations across endpoints in a testing host.<br/>
/// The host shares one tracker across its endpoints and awaits completion on disposal. Production<br/>
/// endpoints use a no-op tracker.</summary>
///<remarks>Each side reports what it holds. An exactly-once tessage is in flight while its sender's delivery stream holds<br/>
/// it, which is until its receiver acknowledged it and the sender marked it as received, and while an endpoint's inbox is to<br/>
/// handle it. Sender and receiver track handling separately. A receiver that already admitted the tessage, as when
/// the sender's previous process ended before it marked the tessage as received, acknowledges the redelivery as a duplicate,<br/>
/// and handles nothing. A best-effort sender counts delivery until the post ends or the tevent is dropped. Its subscriber<br/>
/// counts handling from arrival until it has handled or dropped the tevent, even when it reports to a different tracker.</remarks>
interface ITessagesInFlightTracker
{
    ///<summary>Waits without blocking a thread until no tessages are in flight. The default timeout is ten seconds.</summary>
    Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride);

    ///<summary>Counts a receiver's backlog as in flight until every row read from it is queued for delivery.</summary>
    void ExactlyOnceBacklogLoadStarted();

    ///<summary>Ends the count for a backlog whose rows were queued, or whose load stopped early.</summary>
    void ExactlyOnceBacklogLoadFinished();

    ///<summary>Starts tracking installation of a connection to <paramref name="peerId"/> before recording the peer.<br/>
    /// Tracking ends when the delivery stream starts tracking its backlog or when the connection is disposed.</summary>
    void ConnectionInstallationStarted(EndpointId peerId);

    ///<summary>Ends tracking of connection installation for <paramref name="peerId"/>.</summary>
    void ConnectionInstallationFinished(EndpointId peerId);

    ///<summary>A unit of work committed exactly-once tessages, or a delivery stream started: a round of the outbox's numbering is due,<br/>
    /// to assign sequence numbers and enqueue tessages for delivery. In flight until the round completes
    /// (<see cref="OutboxNumberingRan"/>), or the numbering stopped first.</summary>
    void OutboxNumberingDue();

    ///<summary>The round that <see cref="OutboxNumberingDue"/> counted has run, or the numbering stopped before it did.</summary>
    void OutboxNumberingRan();

    ///<summary>The sender queued <paramref name="transportTessage"/> for best-effort delivery to <paramref name="remoteEndpointId"/>.<br/>
    /// It stays in flight until <see cref="BestEffortDeliveryEnded"/>.</summary>
    void QueuedForBestEffortDelivery(TransportTessage.Outgoing transportTessage, EndpointId remoteEndpointId);

    ///<summary>The sender finished posting <paramref name="transportTessage"/> to <paramref name="remoteEndpointId"/> or dropped it.<br/>
    /// A failed post can leave the subscriber still handling the tevent.</summary>
    void BestEffortDeliveryEnded(TransportTessage.Outgoing transportTessage, EndpointId remoteEndpointId);

    ///<summary>Tracks <paramref name="transportTessage"/> until <see cref="ExactlyOnceDeliveryCompleted"/>.<br/>
    /// The timeout report includes the current <paramref name="deliveryStreamStep"/>.</summary>
    void QueuedForExactlyOnceDelivery(TransportTessage.Outgoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamStep);

    ///<summary>The sender's exactly-once delivery stream to <paramref name="receiverId"/> is done with<br/>
    /// <paramref name="transportTessage"/>: the receiver acknowledged it, and the sender marked it as received. Should the<br/>
    /// marking fail, the stream reports that failure, and the sender's next process delivers the tessage again.</summary>
    void ExactlyOnceDeliveryCompleted(TransportTessage.Outgoing transportTessage, EndpointId receiverId);

    ///<summary>Tracks handling of <paramref name="tessage"/> until <see cref="HandlingEnded"/>.<br/>
    /// Tracking starts at arrival for best-effort subscribers, at enqueue for the inbox and at commit<br/>
    /// for self-sends. The timeout report includes <paramref name="handlingStep"/> when available.</summary>
    void EnqueuedForHandling(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingStep);

    ///<summary>The endpoint <paramref name="handlingEndpointId"/> handled <paramref name="tessage"/>, dropped a best-effort tevent<br/>
    /// or marked a tessage failed with <paramref name="exception"/>.</summary>
    void HandlingEnded(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception? exception);

    ///<summary>Records the exception from the latest failed handling attempt for the timeout report.<br/>
    /// The tessage remains in flight until handling ends, including any retries.</summary>
    void HandlingAttemptFailed(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception exception);

    ///<summary>A tevent was queued on one observer's dispatch queue — observation work now in flight until the matching<br/>
    /// <see cref="TeventObservationDispatched"/>. Reported per matching observer: a tevent three observers observe is three<br/>
    /// queued observations.</summary>
    void TeventObservationQueued(Type wrapperTeventType);
    ///<summary>One queued observation of <paramref name="wrapperTeventType"/> was dispatched: its observer invocation has<br/>
    /// completed — however it fared, since a throwing observer's failure surfaces through the background-exception reporter,<br/>
    /// not through the tracker.</summary>
    void TeventObservationDispatched(Type wrapperTeventType);
}
