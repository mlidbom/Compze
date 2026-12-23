using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.TessageBus._private.TessageHandling.Dispatching;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Tessaging._private.HandlerAvailability;

///<summary>Waits for a send to have a single handler, up to the endpoint's <see cref="HandlerAvailabilityTimeout"/>.<br/>
/// This lets a send overlap initial discovery, a restart or a handler replacement.</summary>
/// <remarks>The router rechecks availability under its state lock when routes or known peers change<br/>
/// (<see cref="ITessagingRouter.TryAwaitRoutingConditionAsync"/>).</remarks>
interface IHandlerAvailability
{
   ///<summary>Waits for the connected endpoint that <paramref name="tessage"/> goes to: the one it is addressed to, for an<br/>
   /// <see cref="IEndpointAddressedTypermediaTessage"/>, and otherwise the only one handling its type.<br/>
   /// On timeout, and at once when the endpoint's stop has ended its discovery of other endpoints, it throws. A<br/>
   /// <see cref="NoHandlerForTypermediaTypeException"/> distinguishes offline handlers from unknown ones. A<br/>
   /// <see cref="MultipleHandlersForTypermediaTypeException"/> identifies conflicting live handlers.</summary>
   Task<EndpointAddress> AwaitTypermediaHandlerAddressAsync(ITypermediaTessage tessage, CancellationToken cancellationToken);

   ///<summary>The synchronous form of <see cref="AwaitTypermediaHandlerAddressAsync"/>, for a synchronous call: it waits on<br/>
   /// the calling thread, which the router's updates wake directly, with no thread-pool thread.</summary>
   EndpointAddress AwaitTypermediaHandlerAddress(ITypermediaTessage tessage, CancellationToken cancellationToken);

   ///<summary>Binds a tommand to the live handler or the sole known handler, even if offline.<br/>
   /// With no known handler or multiple offline handlers, the send waits until one becomes available.<br/>
   /// On timeout, and at once when the endpoint's stop has ended its discovery of other endpoints, it throws<br/>
   /// <see cref="NoHandlerForTessageTypeException"/> or <see cref="MultipleHandlersForTessageTypeException"/>.</summary>
   /// <remarks>Binding precedes storage. Each tommand stays on its sender and receiver pair's single ordered<br/>
   /// delivery stream, with duplicate detection by the receiver, even after handler replacement.</remarks>
   Task<EndpointId> AwaitBindableReceiverAsync(Type tommandType, CancellationToken cancellationToken);

   ///<summary>The synchronous form of <see cref="AwaitBindableReceiverAsync"/>, for a synchronous send: the same bind, within the same<br/>
   /// timeout, failing the same way, waiting on the calling thread, which the router's monitor wakes directly.</summary>
   EndpointId AwaitBindableReceiver(Type tommandType, CancellationToken cancellationToken);

   ///<summary>Readiness (see <see cref="IEndpoint.AwaitReadinessAsync"/>): completes when a handler for every type in<br/>
   /// <paramref name="readinessTypes"/> is available — the endpoint's own handler map serves it, an exactly-once tommand type has
   /// a bindable receiver, or a request/response type has exactly one live route, or at least one if it is an<br/>
   /// <see cref="IEndpointAddressedTypermediaTessage"/>: precisely the availability a send would<br/>
   /// not have to wait for. Waits at most <paramref name="timeout"/> — null means the endpoint's declared<br/>
   /// handler-availability timeout — then throws <see cref="EndpointNotReadyException"/> listing unavailable types<br/>
   /// and any known handlers. <paramref name="cancellationToken"/> ends the wait.</summary>
   Task AwaitHandlersAsync(ReadinessTypes readinessTypes, TimeSpan? timeout, CancellationToken cancellationToken);
}
