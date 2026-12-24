using Compze.Tessaging._private.Transport;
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
    ///<summary>Maintains connections to registered endpoints other than <paramref name="ownAddress"/>.<br/>
    /// A new address for the same endpoint replaces the connection. The outbox retains pending deliveries<br/>
    /// for that endpoint while it is offline. Local sends use the handler map and never cross the wire.</summary>
    /// <remarks>Initial reconciliation finishes before this method returns. A null <paramref name="endpointRegistry"/><br/>
    /// disables discovery. When two instances of the same best-effort endpoint discover each other, the older<br/>
    /// instance stops and the newer repeats <paramref name="ownAnnouncement"/>.</remarks>
    Task StartMaintainingConnectionsAsync(IEndpointRegistry? endpointRegistry, EndpointAddress ownAddress, EndpointAddressAnnouncement ownAnnouncement, CancellationToken cancellationToken);
    ///<summary>Records that the endpoint's stop has been requested. The router works on until <see cref="Stop"/>, since the stop first waits<br/>
    /// for work that may call other endpoints.</summary>
    void OnStopRequested();
    ///<summary>True once the endpoint's stop has been requested: a call that another endpoint rejected, or that couldn't reach it, then no<br/>
    /// longer waits for that endpoint's next process, since the endpoint's own stop may be waiting for the call. Becoming true has<br/>
    /// each wait's condition checked again, as a route update does.</summary>
    bool IsStopRequested { get; }
    void Stop();
    ///<summary>True once the endpoint's stop has stopped the router: it discovers and connects to no endpoint any more. Becoming true<br/>
    /// ends no wait by itself, but has each wait's condition checked again, as a route update does.</summary>
    bool IsStopped { get; }
    ///<summary>Closes the routes that tueries and typermedia tommands take to other endpoints: <see cref="GetTypermediaRoutes"/> throws from now<br/>
    /// on. The endpoint's stop calls it once all the work that it waits for has ended, or has outlived the stop's final join.</summary>
    void CloseTypermediaRoutes();
    ///<summary>Closes <paramref name="route"/>, whose endpoint has rejected a call because it is stopping: <see cref="GetTypermediaRoutes"/> returns no<br/>
    /// route over its connection from now on. The endpoint's next process gets a connection, and so a route, of its own, also when it<br/>
    /// listens at the same address.</summary>
    ///<remarks>It closes the connection for calls only. Exactly-once and best-effort delivery over it have their own handling of an<br/>
    /// endpoint that stops.</remarks>
    void CloseTypermediaRoute(TypermediaRoute route);
    ///<summary>Closes <paramref name="route"/>, whose endpoint a call couldn't reach, as <paramref name="failure"/> says, as<br/>
    /// <see cref="CloseTypermediaRoute"/> does, but only until the router finds that the same process can be reached after all.</summary>
    void SuspendTypermediaRoute(TypermediaRoute route, PeerExchangeFailedException failure);
    void StartDelivery();
    Task StopDeliveryAsync(Action<string> reportStopPhase);
    ///<summary>Finds a live handler connection for <paramref name="tommandType"/> or returns null.<br/>
    /// A send may still bind to a sole known offline handler via <see cref="IPeerRegistry.GetHandlerIds"/>.</summary>
    ///<remarks>Once the router has stopped, it returns the connection that was live then: a send from a handler that the endpoint's<br/>
    /// stop waits for binds to the same receiver as before the stop, and the endpoint's next start delivers the tommand.</remarks>
    ITessagingInboxConnection? FindLiveHandlerConnection(Type tommandType);
    ///<summary>Whether a live connection to the endpoint currently exists that is open for calls — the router's definition of the peer being<br/>
    /// up, which the internal specifications observe to script downtime and return deterministically.</summary>
    bool HasLiveConnectionTo(EndpointId endpointId);
    ///<summary>Returns all live routes for <paramref name="tessageType"/> that are neither closed nor suspended (<see cref="CloseTypermediaRoute"/>, <see cref="SuspendTypermediaRoute"/>). A send requires a single route.<br/>
    /// Throws if the endpoint has no discovery registry, or once <see cref="CloseTypermediaRoutes"/> has been called.</summary>
    ///<remarks>Between <see cref="Stop"/> and <see cref="CloseTypermediaRoutes"/>, it returns the routes that were live as the router stopped,<br/>
    /// so that work the endpoint's stop waits for can still call the endpoints that were connected. The connections that carry the<br/>
    /// calls stay open until the endpoint's container is disposed.</remarks>
    IReadOnlyList<TypermediaRoute> GetTypermediaRoutes(Type tessageType);

    ///<summary>Waits without blocking a thread for <paramref name="condition"/> to hold under the router lock.<br/>
    /// Rechecks the condition on route updates and after recording peer advertisements. Returns false on<br/>
    /// timeout, leaving the last snapshot available for diagnostics. Exceptions propagate immediately.</summary>
    Task<bool> TryAwaitRoutingConditionAsync(Func<bool> condition, WaitTimeout timeout, CancellationToken cancellationToken = default);

    ///<summary>The synchronous form of <see cref="TryAwaitRoutingConditionAsync"/>, for a synchronous call:<br/>
    /// it blocks the calling thread, which such a call holds anyway, and the router's updates wake it directly, with no<br/>
    /// thread-pool thread.</summary>
    bool TryAwaitRoutingCondition(Func<bool> condition, WaitTimeout timeout, CancellationToken cancellationToken = default);

    ///<summary>Registered endpoints skipped because their transport protocol version differs from this process's.<br/>
    /// Timeout diagnostics list them as potential handlers.</summary>
    IReadOnlyList<ProtocolIncompatibleEndpoint> ProtocolIncompatibleEndpoints { get; }
}
