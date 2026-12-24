using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Tessaging._private.HandlerAvailability;

///<summary>One call's waiting for the connected endpoint that its tessage goes to: the one it is addressed to, for an<br/>
/// <see cref="IEndpointAddressedTypermediaTessage"/>, and otherwise the only one handling its type.</summary>
///<remarks>A call waits again each time the endpoint it was sent to rejects it because it is stopping (<see cref="CloseRoute"/>), or can't be<br/>
/// reached (<see cref="SuspendRoute"/>), and a tuery once when its connection is lost (<see cref="ResumeAfterLostConnection"/>). All its waits together take at most the <see cref="HandlerAvailabilityTimeout"/> of the endpoint that<br/>
/// makes the call, however many processes it meets.</remarks>
interface ITypermediaRouteWait
{
   ///<summary>Waits for the one route the tessage can take. On timeout, and at once when the endpoint's stop has ended its discovery of other<br/>
   /// endpoints, it throws. A <see cref="NoHandlerForTypermediaTypeException"/> distinguishes offline handlers from unknown ones. A<br/>
   /// <see cref="MultipleHandlersForTypermediaTypeException"/> identifies conflicting live handlers.</summary>
   ///<remarks>Once the call has been sent in vain, it waits only until the stop of the endpoint making the call is requested, since that stop may<br/>
   /// be waiting for the call. It then throws what the call last failed with.</remarks>
   Task<TypermediaRoute> AwaitRouteAsync(CancellationToken cancellationToken);

   ///<summary>The synchronous form of <see cref="AwaitRouteAsync"/>, for a synchronous call: it waits on the calling thread, which the<br/>
   /// router's updates wake directly, with no thread-pool thread.</summary>
   TypermediaRoute AwaitRoute(CancellationToken cancellationToken);

   ///<summary>Closes <paramref name="route"/>, whose endpoint rejected the call with <paramref name="rejection"/> because it is stopping, for<br/>
   /// this call and every other, so that the next wait is for another route.</summary>
   void CloseRoute(TypermediaRoute route, PeerExchangeFailedException rejection);

   ///<summary>Suspends <paramref name="route"/>, whose endpoint the call couldn't reach, for this call and every other. The next wait is for another<br/>
   /// route, or for this one, should the router find that the same process can be reached after all. The time it took to fail with<br/>
   /// <paramref name="failure"/> counts as waiting.</summary>
   void SuspendRoute(TypermediaRoute route, PeerExchangeFailedException failure);

   ///<summary>Has the call wait again after the connection to the endpoint that had it was lost, as <paramref name="lostConnection"/> says. The route<br/>
   /// stays open, since the endpoint's process may still be there: sending over the route again shows whether it is. The time the endpoint had<br/>
   /// the call doesn't count as waiting.</summary>
   void ResumeAfterLostConnection(PeerExchangeFailedException lostConnection);
}
