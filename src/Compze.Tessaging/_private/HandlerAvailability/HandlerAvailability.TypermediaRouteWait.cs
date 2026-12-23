using Compze.Tessaging._private.Routing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Tessaging._private.HandlerAvailability;

partial class HandlerAvailability
{
   ///<summary>Tracks the live routes one typermedia tessage could travel, for the duration of its send. Each router update<br/>
   /// evaluates <see cref="IsSettled"/> again, until one route is found, the endpoint's stop stops the router, or the<br/>
   /// handler-availability timeout expires.</summary>
   ///<remarks>The last evaluation determines which exception to report: a new lookup could see a handler that connected<br/>
   /// after the timeout. The router rechecks the condition on route and advertisement changes.</remarks>
   abstract class TypermediaRouteWait
   {
      internal static TypermediaRouteWait Create(HandlerAvailability availability, ITypermediaTessage tessage) =>
         tessage is IEndpointAddressedTypermediaTessage addressed
            ? new AddressedEndpointRouteWait(availability, addressed)
            : new SoleHandlerRouteWait(availability, tessage.GetType());

      readonly HandlerAvailability _availability;
      bool _isRouterStopped;

      protected TypermediaRouteWait(HandlerAvailability availability, Type tessageType)
      {
         _availability = availability;
         TessageType = tessageType;
      }

      protected Type TessageType { get; }
      protected IReadOnlyList<TypermediaRoute> LiveRoutes { get; private set; } = [];
      protected IReadOnlyList<ProtocolIncompatibleEndpoint> IncompatibleEndpoints { get; private set; } = [];
      protected ITessagingRouter Router => _availability._router;

      ///<summary>The known peers whose last-known advertisement serves the tessage's type.</summary>
      protected IReadOnlyList<EndpointId> KnownHandlerIds => _availability._peerRegistry.GetHandlerIds(TessageType);

      ///<summary>Whether waiting longer can change nothing: the one route is found, or the router has stopped, so that no endpoint can<br/>
      /// connect any more.</summary>
      internal virtual bool IsSettled()
      {
         _isRouterStopped = Router.IsStopped;
         IncompatibleEndpoints = Router.ProtocolIncompatibleEndpoints;
         LiveRoutes = SelectUsableRoutes(Router.GetTypermediaRoutes(TessageType));
         return LiveRoutes.Count == 1 || _isRouterStopped;
      }

      ///<summary>Returns the address of the one route, once the wait for <see cref="IsSettled"/> has ended, or throws an exception that says<br/>
      /// why there is none.</summary>
      internal EndpointAddress GetAddressOrThrow() =>
         LiveRoutes.Count == 1 ? LiveRoutes[0].Address : throw CreateException(_availability.GetWaitEndReason(_isRouterStopped));

      protected abstract IReadOnlyList<TypermediaRoute> SelectUsableRoutes(IReadOnlyList<TypermediaRoute> liveRoutes);

      protected abstract Exception CreateException(HandlerWaitEndReason waitEndReason);
   }

   ///<summary>Waits for the one endpoint that handles the tessage's type.</summary>
   sealed class SoleHandlerRouteWait(HandlerAvailability availability, Type tessageType) : TypermediaRouteWait(availability, tessageType)
   {
      protected override IReadOnlyList<TypermediaRoute> SelectUsableRoutes(IReadOnlyList<TypermediaRoute> liveRoutes) => liveRoutes;

      protected override Exception CreateException(HandlerWaitEndReason waitEndReason) =>
         LiveRoutes.Count == 0
            ? NoHandlerForTypermediaTypeException.FromEndpointWithoutRoute(TessageType, KnownHandlerIds, IncompatibleEndpoints, waitEndReason)
            : MultipleHandlersForTypermediaTypeException.FromAmbiguousRoutes(TessageType, [..LiveRoutes.Select(route => route.HandlerEndpointId)], waitEndReason);
   }

   ///<summary>Waits for the endpoint the tessage is addressed to, whichever other endpoints handle its type.</summary>
   sealed class AddressedEndpointRouteWait : TypermediaRouteWait
   {
      readonly EndpointId _endpoint;
      bool _isConnected;

      internal AddressedEndpointRouteWait(HandlerAvailability availability, IEndpointAddressedTypermediaTessage tessage) : base(availability, tessage.GetType()) =>
         _endpoint = tessage.Endpoint;

      internal override bool IsSettled()
      {
         _isConnected = Router.HasLiveConnectionTo(_endpoint);
         return base.IsSettled();
      }

      protected override IReadOnlyList<TypermediaRoute> SelectUsableRoutes(IReadOnlyList<TypermediaRoute> liveRoutes) =>
         [..liveRoutes.Where(route => route.HandlerEndpointId == _endpoint)];

      protected override Exception CreateException(HandlerWaitEndReason waitEndReason) =>
         _isConnected
            ? NoHandlerForTypermediaTypeException.FromConnectedAddressedEndpointWithoutHandler(TessageType, _endpoint, waitEndReason)
            : NoHandlerForTypermediaTypeException.FromDisconnectedAddressedEndpoint(TessageType, _endpoint, isKnownHandler: KnownHandlerIds.Contains(_endpoint), IncompatibleEndpoints, waitEndReason);
   }
}
