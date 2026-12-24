using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging._private.Routing;

///<summary>A connected endpoint advertising a typermedia handler and the address that accepts its tessages.<br/>
/// <see cref="HandlerAvailability.ITypermediaRouteWait"/> waits for a single route.</summary>
class TypermediaRoute
{
   ///<summary>The connection the route leads over, which <see cref="ITessagingRouter.CloseTypermediaRoute"/> closes for calls. An endpoint's<br/>
   /// next process has a connection of its own, even when it listens at the same <see cref="Address"/>.</summary>
   internal TessagingConnection Connection { get; }

   ///<summary>The identity of the connected endpoint advertising the handler.</summary>
   internal EndpointId HandlerEndpointId => Connection.EndpointInformation.Id;

   ///<summary>Where the handler endpoint listens — the address the typermedia tessage travels to.</summary>
   internal EndpointAddress Address => Connection.RemoteAddress;

   internal TypermediaRoute(TessagingConnection connection) => Connection = connection;
}
