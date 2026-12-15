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
/// and handles nothing. A best-effort tevent is in flight from its queueing until its subscriber handled it, or it was dropped.</remarks>
interface ITessagesInFlightTracker
{
    ///<summary>Completes when nothing is in flight, holding no thread while it waits; throws when <paramref name="timeoutOverride"/>, or 10 seconds, passes first.</summary>
    Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride);

    ///<summary>Counts a receiver's backlog as in flight until every row read from it is queued for delivery.</summary>
    void BeganLoadingExactlyOnceBacklog();

    ///<summary>Ends the count for a backlog whose rows were queued, or whose load stopped early.</summary>
    void FinishedLoadingExactlyOnceBacklog();

    ///<summary>A unit of work committed exactly-once tessages, or a delivery stream started: a round of the outbox's numbering is due,<br/>
    /// to give committed rows their sequence numbers and hand them to the streams. In flight until it has run<br/>
    /// (<see cref="OutboxNumberingRan"/>), or the numbering stopped first.</summary>
    void OutboxNumberingDue();

    ///<summary>The round that <see cref="OutboxNumberingDue"/> counted has run, or the numbering stopped before it did.</summary>
    void OutboxNumberingRan();

    ///<summary>The best-effort tier queued <paramref name="transportTessage"/> for <paramref name="remoteEndpointId"/>: in flight<br/>
    /// until that endpoint has handled it (<see cref="DoneWith"/>), or the tier dropped it (<see cref="DroppedBeforeDelivery"/>).</summary>
    void QueuedForBestEffortDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId);

    ///<summary>The sender's exactly-once delivery stream to <paramref name="receiverId"/> took <paramref name="transportTessage"/><br/>
    /// into its queue: in flight until the stream is done with it (<see cref="ExactlyOnceDeliveryCompleted"/>). The stream tells what<br/>
    /// it is doing through <paramref name="deliveryStreamsStep"/>, which the at-rest wait's timeout shows.</summary>
    void QueuedForExactlyOnceDelivery(TransportTessage.OutGoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamsStep);

    ///<summary>The sender's exactly-once delivery stream to <paramref name="receiverId"/> is done with<br/>
    /// <paramref name="transportTessage"/>: the receiver acknowledged it, and the sender marked it as received. Should the<br/>
    /// marking fail, the stream reports that failure, and the sender's next process delivers the tessage again.</summary>
    void ExactlyOnceDeliveryCompleted(TransportTessage.OutGoing transportTessage, EndpointId receiverId);

    ///<summary>The endpoint <paramref name="handlingEndpointId"/>'s inbox is to handle <paramref name="tessage"/>: in flight<br/>
    /// until it is done with it (<see cref="DoneWith"/>). Reported as the tessage is taken into the inbox's line: at its<br/>
    /// admission, by the recovery scan, at a retry of a tessage marked failed, and, for a tessage the endpoint sent itself, as<br/>
    /// its sender commits. The inbox tells what it is doing with the tessage through <paramref name="handlingsStep"/>, which the<br/>
    /// at-rest wait's timeout shows.</summary>
    void EnqueuedForHandling(TransportTessage.InComing tessage, EndpointId handlingEndpointId, TessageHolderStep handlingsStep);

    ///<summary>The endpoint <paramref name="handlingEndpointId"/> is done with <paramref name="tessage"/>: it handled it, or<br/>
    /// marked it failed with <paramref name="exception"/>.</summary>
    void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception);

    ///<summary>A try of <paramref name="tessage"/>'s handling in <paramref name="handlingEndpointId"/> failed with<br/>
    /// <paramref name="exception"/>, and the tessage is tried again or marked failed: still in flight. The at-rest wait's<br/>
    /// timeout shows each tessage's last failed try, so a test whose handler keeps failing says why it didn't come to rest.</summary>
    void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception);

    ///<summary>A queued tessage was dropped without being handled by <paramref name="remoteEndpointId"/> — on the best-effort tier,<br/>
    /// the one tessage in flight at a delivery failure (see <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c>).<br/>
    /// Nothing further will happen with it, so it is no longer in flight to that endpoint.</summary>
    void DroppedBeforeDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId);

    ///<summary>A tevent was queued on one observer's dispatch queue — observation work now in flight until the matching<br/>
    /// <see cref="TeventObservationDispatched"/>. Reported per matching observer: a tevent three observers observe is three<br/>
    /// queued observations.</summary>
    void TeventObservationQueued(Type wrapperTeventType);
    ///<summary>One queued observation of <paramref name="wrapperTeventType"/> was dispatched: its observer invocation has<br/>
    /// completed — however it fared, since a throwing observer's failure surfaces through the background-exception reporter,<br/>
    /// not through the tracker.</summary>
    void TeventObservationDispatched(Type wrapperTeventType);
}
