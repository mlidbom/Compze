using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Tessaging._private.HandlerAvailability;

///<summary>One call's waiting for the connected endpoint that its tessage goes to: the one it is addressed to, for an<br/>
/// <see cref="IEndpointAddressedTypermediaTessage"/>, and otherwise the only one handling its type.</summary>
///<remarks>A call waits again each time the endpoint it was sent to rejects it because it is stopping (<see cref="CloseRejectedRoute"/>). All its<br/>
/// waits together take at most the endpoint's <see cref="HandlerAvailabilityTimeout"/>, however many stopping processes it meets.</remarks>
interface ITypermediaRouteWait
{
   ///<summary>Waits for the one route the tessage can take. On timeout, and at once when the endpoint's stop has ended its discovery of other<br/>
   /// endpoints, it throws. A <see cref="NoHandlerForTypermediaTypeException"/> distinguishes offline handlers from unknown ones. A<br/>
   /// <see cref="MultipleHandlersForTypermediaTypeException"/> identifies conflicting live handlers.</summary>
   ///<remarks>Once an endpoint has rejected the call, it waits only until the stop of the endpoint making the call is requested, since that stop may<br/>
   /// be waiting for the call. It then throws the <see cref="EndpointStoppingBeforeExecutionException"/> that the call was rejected with.</remarks>
   Task<TypermediaRoute> AwaitRouteAsync(CancellationToken cancellationToken);

   ///<summary>The synchronous form of <see cref="AwaitRouteAsync"/>, for a synchronous call: it waits on the calling thread, which the<br/>
   /// router's updates wake directly, with no thread-pool thread.</summary>
   TypermediaRoute AwaitRoute(CancellationToken cancellationToken);

   ///<summary>Closes <paramref name="route"/>, whose endpoint rejected the call with <paramref name="rejection"/> because it is stopping, for<br/>
   /// this call and every other, so that the next wait is for another route.</summary>
   void CloseRejectedRoute(TypermediaRoute route, EndpointStoppingBeforeExecutionException rejection);
}
