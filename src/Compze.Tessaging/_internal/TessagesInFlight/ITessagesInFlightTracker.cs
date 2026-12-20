using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine._private;
using Compze.Threading;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.TessagesInFlight;

namespace Compze.Tessaging._internal.TessagesInFlight;

///<summary>The testing device that answers whether any tessaging work is in flight in the compositions reporting to it:<br/>
/// tessages a sender still delivers or an endpoint is still to handle, and tevents queued for observation but not yet<br/>
/// dispatched (the engine's <see cref="TeventObservationDispatcher"/> reports those transitions). The testing host hands one<br/>
/// tracker to every endpoint it registers and awaits its at-rest on dispose, so a test cannot pass with work still in flight;<br/>
/// production compositions run the null tracker — the production-honest await is quiescence, not this device.</summary>
///<remarks>Each side reports what it holds. An exactly-once tessage is in flight while its sender's delivery stream holds<br/>
/// it, which is until its receiver acknowledged it and the sender marked it as received, and while an endpoint's inbox is to<br/>
/// handle it. The sender never answers for the receiver's handling: a receiver that already admitted the tessage, as when<br/>
/// the sender's previous process ended before it marked the tessage as received, acknowledges the redelivery as a duplicate,<br/>
/// and handles nothing. A best-effort sender counts delivery until the post ends or the tevent is dropped. Its subscriber<br/>
/// counts handling from arrival until it has handled or dropped the tevent, even when it reports to a different tracker.</remarks>
interface ITessagesInFlightTracker
{
    ///<summary>Completes when nothing is in flight, holding no thread while it waits; throws when <paramref name="timeoutOverride"/>, or 10 seconds, passes first.</summary>
    Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride);

    ///<summary>Counts a receiver's backlog as in flight until every row read from it is queued for delivery.</summary>
    void BeganLoadingExactlyOnceBacklog();

    ///<summary>Ends the count for a backlog whose rows were queued, or whose load stopped early.</summary>
    void FinishedLoadingExactlyOnceBacklog();

    ///<summary>An endpoint began installing a connection to <paramref name="peerId"/>: in flight until<br/>
    /// <see cref="FinishedInstallingAConnectionTo"/>. It begins before the endpoint records the peer, from when what the endpoint<br/>
    /// publishes fans out to the peer, and ends once the connection's delivery has started, from when its exactly-once stream<br/>
    /// counts what the endpoint owes the peer itself, or once the connection is disposed first.</summary>
    void BeganInstallingAConnectionTo(EndpointId peerId);

    ///<summary>Ends the count <see cref="BeganInstallingAConnectionTo"/> began for a connection to <paramref name="peerId"/>.</summary>
    void FinishedInstallingAConnectionTo(EndpointId peerId);

    ///<summary>A unit of work committed exactly-once tessages, or a delivery stream started: a round of the outbox's numbering is due,<br/>
    /// to give committed rows their sequence numbers and hand them to the streams. In flight until it has run<br/>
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

    ///<summary>The sender's exactly-once delivery stream to <paramref name="receiverId"/> took <paramref name="transportTessage"/><br/>
    /// into its queue: in flight until the stream is done with it (<see cref="ExactlyOnceDeliveryCompleted"/>). The stream tells what<br/>
    /// it is doing through <paramref name="deliveryStreamsStep"/>, which the at-rest wait's timeout shows.</summary>
    void QueuedForExactlyOnceDelivery(TransportTessage.Outgoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamsStep);

    ///<summary>The sender's exactly-once delivery stream to <paramref name="receiverId"/> is done with<br/>
    /// <paramref name="transportTessage"/>: the receiver acknowledged it, and the sender marked it as received. Should the<br/>
    /// marking fail, the stream reports that failure, and the sender's next process delivers the tessage again.</summary>
    void ExactlyOnceDeliveryCompleted(TransportTessage.Outgoing transportTessage, EndpointId receiverId);

    ///<summary>The endpoint <paramref name="handlingEndpointId"/> took <paramref name="tessage"/> for handling until <see cref="DoneWith"/>.<br/>
    /// A best-effort subscriber reports it on arrival, before it waits its turn. An inbox reports it when it joins the line<br/>
    /// on admission, recovery or a retry of a tessage marked failed. For a tessage sent to the same endpoint, the sender<br/>
    /// reports it on commit. The inbox supplies <paramref name="handlingsStep"/> for the wait's timeout message.</summary>
    void EnqueuedForHandling(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingsStep);

    ///<summary>The endpoint <paramref name="handlingEndpointId"/> handled <paramref name="tessage"/>, dropped a best-effort tevent<br/>
    /// or marked a tessage failed with <paramref name="exception"/>.</summary>
    void DoneWith(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception? exception);

    ///<summary>A try of <paramref name="tessage"/>'s handling in <paramref name="handlingEndpointId"/> failed with<br/>
    /// <paramref name="exception"/>, and the tessage is tried again or marked failed: still in flight. The at-rest wait's<br/>
    /// timeout shows each tessage's last failed try, so a test whose handler keeps failing says why it didn't come to rest.</summary>
    void FailedTry(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception exception);

    ///<summary>A tevent was queued on one observer's dispatch queue — observation work now in flight until the matching<br/>
    /// <see cref="TeventObservationDispatched"/>. Reported per matching observer: a tevent three observers observe is three<br/>
    /// queued observations.</summary>
    void TeventObservationQueued(Type wrapperTeventType);
    ///<summary>One queued observation of <paramref name="wrapperTeventType"/> was dispatched: its observer invocation has<br/>
    /// completed — however it fared, since a throwing observer's failure surfaces through the background-exception reporter,<br/>
    /// not through the tracker.</summary>
    void TeventObservationDispatched(Type wrapperTeventType);
}
