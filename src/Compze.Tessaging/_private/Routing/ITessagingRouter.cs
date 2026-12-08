using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Discovery._private;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;

namespace Compze.Tessaging._private.Routing;

interface ITessagingRouter
{
    ///<summary>Connects to every endpoint the registry currently lists — minus the endpoint's own announced address<br/>
    /// (<paramref name="ownAddress"/>), because routes lead only to <em>other</em> endpoints: the roster serves in-roster<br/>
    /// tommands inline and the endpoint's own tevent subscriptions by in-boundary participation, so nothing self-addressed ever<br/>
    /// crosses the wire — and keeps reconciling the connections with<br/>
    /// the registry's membership until delivery stops: an endpoint that appears is connected, one whose address disappears is<br/>
    /// disconnected (its undelivered tessages wait in the outbox's storage for its return), and one that reappears at a new<br/>
    /// address — addresses are per-instance, identity is the <see cref="EndpointId"/> — has its connection replaced, its<br/>
    /// undelivered backlog following it. Reconciliation waits on the registry's change signal<br/>
    /// (<see cref="IEndpointRegistry.AwaitPossibleMembershipChange"/>), so membership changes propagate at signal latency. The<br/>
    /// first reconciliation completes before this method returns, so startup sees the registry's current membership connected.<br/>
    /// A null <paramref name="endpointRegistry"/> means the endpoint declared no discovery: it serves whatever reaches it, and<br/>
    /// its own roster serves its sends inline, but it connects to no other endpoint. <paramref name="cancellationToken"/>, cancelled<br/>
    /// when the start is cancelled or a stop interrupts it, ends the first reconciliation, and this method throws.</summary>
    ///<remarks>An address where another instance of this endpoint answers is never connected to. Of the two instances, the older<br/>
    /// stops, and the newer makes <paramref name="ownAnnouncement"/> again, so that the registry lists it rather than the older one.</remarks>
    Task StartMaintainingConnectionsAsync(IEndpointRegistry? endpointRegistry, EndpointAddress ownAddress, EndpointAddressAnnouncement ownAnnouncement, CancellationToken cancellationToken);
    void Stop();
    void StartDelivery();
    Task StopDeliveryAsync(Action<string> reportStopPhase);
    ///<summary>The live connection to the endpoint whose current advertisement handles the tommand type<br/>
    /// <paramref name="tommandType"/> — null when no connected endpoint does. Deliberately liveness-only: a tommand binds to<br/>
    /// its one specific receiver at send time, preferring the live handler and falling back to the sole remembered one<br/>
    /// (see <see cref="IPeerRegistry.HandlerIdsFor"/>), so a handler being down never makes the send explode.</summary>
    ITessagingInboxConnection? LiveConnectionToHandlerFor(Type tommandType);
    ///<summary>Whether a live connection to the endpoint currently exists — the router's definition of the peer being up,<br/>
    /// which the internal specifications observe to script downtime and return deterministically.</summary>
    bool HasLiveConnectionTo(EndpointId endpointId);
    ///<summary>The live connection to the endpoint whose current advertisement handles <paramref name="tommandType"/>, to enqueue on a<br/>
    /// tommand that a unit of work has just committed to the outbox: as <see cref="LiveConnectionToHandlerFor"/>, but none once the<br/>
    /// router has stopped, and never throwing. The tommand then waits in the outbox for the backlog that the endpoint's next start<br/>
    /// loads, since the commit has happened, and nothing may fail the unit of work after it.</summary>
    ITessagingInboxConnection? LiveConnectionToHandlerForACommittedTommand(Type tommandType);

    ///<summary>The connections to every endpoint whose advertised tevent subscriptions match <paramref name="wrappedTevent"/>, to<br/>
    /// enqueue on a tevent that a unit of work has just committed to the outbox. None once the router has stopped, and never throwing:<br/>
    /// the tevent then waits in the outbox for the backlog that the endpoint's next start loads, since the commit has happened, and<br/>
    /// nothing may fail the unit of work after it. Advertised subscriptions are wrapper types, so matching is against the wrapper —<br/>
    /// pure type assignability. Which delivery leg the tevent travels to a matched subscriber is not routing's concern: the published<br/>
    /// tevent's own type decides that (see <see cref="IUnitOfWorkTeventPublisher"/>).</summary>
    IReadOnlyList<ITessagingInboxConnection> SubscriberConnectionsForACommittedTevent(IPublisherTevent<IRemotableTevent> wrappedTevent);

    ///<summary>The live routes for the typermedia tessage type <paramref name="tessageType"/>: every connected endpoint whose<br/>
    /// current advertisement handles it. Request/response routes liveness-only, and interpreting the count is the asker's<br/>
    /// business, not routing's — waiting sends wait, within patience, for the list to become a single entry<br/>
    /// (see <c>IHandlerAvailability</c>). Fails loud when the endpoint declared no discovery registry: with nothing to<br/>
    /// discover through there is nothing to navigate.</summary>
    IReadOnlyList<TypermediaRoute> TypermediaRoutesFor(Type tessageType);

    ///<summary>Awaits, at most <paramref name="patience"/>, until <paramref name="condition"/> returns true — false on exhausted<br/>
    /// patience, with the condition's captures holding whatever its final evaluation saw. The condition is evaluated under the<br/>
    /// router's state lock and re-evaluated on every state update: a connection appearing or dropping, routes rebuilding,<br/>
    /// delivery starting or stopping — and every peer-advertisement recording, because the connect flow always follows a<br/>
    /// recording with a router state update. So a condition reading this router's routes and the peer memory<br/>
    /// (<see cref="IPeerRegistry"/>) wakes and re-evaluates the moment either could have changed — no polling. This is what<br/>
    /// <c>IHandlerAvailability</c>'s waiting sends wait on.</summary>
    ///<remarks>The wait holds no thread: a waiting send can span the endpoint's whole handler-availability patience, and a<br/>
    /// thread parked for that long, when it is a pool thread, starves the pool (<see cref="IAwaitableCriticalSection.TryAwaitAsync"/>).<br/>
    /// A condition that already holds costs no wait at all. A condition that throws — the router's lookups assert the router<br/>
    /// is not stopped — propagates out of the wait immediately.</remarks>
    Task<bool> TryAwaitConnectionsOrPeerMemorySatisfyingAsync(Func<bool> condition, WaitTimeout patience, CancellationToken cancellationToken = default);

    ///<summary>The synchronous form of <see cref="TryAwaitConnectionsOrPeerMemorySatisfyingAsync"/>, for a synchronous call:<br/>
    /// it blocks the calling thread, which such a call holds anyway, and the router's updates wake it directly, with no<br/>
    /// thread-pool thread.</summary>
    bool TryAwaitConnectionsOrPeerMemorySatisfying(Func<bool> condition, WaitTimeout patience, CancellationToken cancellationToken = default);

    ///<summary>The endpoints that the registry lists and this router passed over, because they speak another version of the<br/>
    /// transport protocol than this process: it could not ask them what they serve. A wait for a handler that ran out names<br/>
    /// them, since the handler may be one of theirs.</summary>
    IReadOnlyList<RegisteredEndpointOfAnotherProtocolVersion> RegisteredEndpointsOfAnotherProtocolVersion { get; }
}
