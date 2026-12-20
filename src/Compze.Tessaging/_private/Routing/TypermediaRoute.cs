using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging._private.Routing;

///<summary>A connected endpoint advertising a typermedia handler and the address that accepts its tessages.<br/>
/// <see cref="HandlerAvailability.IHandlerAvailability"/> waits for a single route.</summary>
class TypermediaRoute
{
   ///<summary>The identity of the connected endpoint advertising the handler.</summary>
   internal EndpointId HandlerEndpointId { get; }

   ///<summary>Where the handler endpoint listens — the address the typermedia tessage travels to.</summary>
   internal EndpointAddress Address { get; }

   internal TypermediaRoute(EndpointId handlerEndpointId, EndpointAddress address)
   {
      HandlerEndpointId = handlerEndpointId;
      Address = address;
   }
}
