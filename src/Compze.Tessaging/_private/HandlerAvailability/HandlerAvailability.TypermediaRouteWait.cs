using Compze.Tessaging._private.Routing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Tessaging._private.HandlerAvailability;

partial class HandlerAvailability
{
   ///<summary>Tracks the live routes one typermedia tessage could travel, for the duration of its send. Each router update<br/>
   /// evaluates <see cref="IsSatisfied"/> again, until one route is found or the handler-availability timeout expires.</summary>
   ///<remarks>The last evaluation determines which exception to report on timeout: a new lookup could see a handler that connected<br/>
   /// after the timeout. The router rechecks the condition on route and advertisement changes. A lookup during shutdown fails<br/>
   /// immediately.</remarks>
   abstract class TypermediaRouteWait
   {
      internal static TypermediaRouteWait Create(HandlerAvailability availability, ITypermediaTessage tessage) =>
         tessage is IEndpointAddressedTypermediaTessage addressed
            ? new AddressedEndpointRouteWait(availability, addressed)
            : new SoleHandlerRouteWait(availability, tessage.GetType());

      readonly HandlerAvailability _availability;

      TypermediaRouteWait(HandlerAvailability availability, Type tessageType)
      {
         _availability = availability;
         TessageType = tessageType;
      }

      protected Type TessageType { get; }
      protected IReadOnlyList<TypermediaRoute> LiveRoutes { get; private set; } = [];
      protected IReadOnlyList<ProtocolIncompatibleEndpoint> IncompatibleEndpoints { get; private set; } = [];
      protected TimeSpan Timeout => _availability._timeout.Duration;
      protected ITessagingRouter Router => _availability._router;

      ///<summary>The known peers whose last-known advertisement serves the tessage's type.</summary>
      protected IReadOnlyList<EndpointId> KnownHandlerIds => _availability._peerRegistry.GetHandlerIds(TessageType);

      internal virtual bool IsSatisfied()
      {
         IncompatibleEndpoints = Router.ProtocolIncompatibleEndpoints;
         LiveRoutes = SelectUsableRoutes(Router.GetTypermediaRoutes(TessageType));
         return LiveRoutes.Count == 1;
      }

      internal EndpointAddress Address => LiveRoutes[0].Address;

      protected abstract IReadOnlyList<TypermediaRoute> SelectUsableRoutes(IReadOnlyList<TypermediaRoute> liveRoutes);

      internal abstract Exception CreateTimeoutException();

      ///<summary>Waits for the one endpoint that handles the tessage's type.</summary>
      sealed class SoleHandlerRouteWait(HandlerAvailability availability, Type tessageType) : TypermediaRouteWait(availability, tessageType)
      {
         protected override IReadOnlyList<TypermediaRoute> SelectUsableRoutes(IReadOnlyList<TypermediaRoute> liveRoutes) => liveRoutes;

         internal override Exception CreateTimeoutException() =>
            LiveRoutes.Count == 0
               ? NoHandlerForTypermediaTypeException.FromHandlerAvailabilityTimeout(TessageType, Timeout, KnownHandlerIds, IncompatibleEndpoints)
               : MultipleHandlersForTypermediaTypeException.FromHandlerAvailabilityTimeout(TessageType, Timeout, [..LiveRoutes.Select(route => route.HandlerEndpointId)]);
      }

      ///<summary>Waits for the endpoint the tessage is addressed to, whichever other endpoints handle its type.</summary>
      sealed class AddressedEndpointRouteWait : TypermediaRouteWait
      {
         readonly EndpointId _endpoint;
         bool _isConnected;

         internal AddressedEndpointRouteWait(HandlerAvailability availability, IEndpointAddressedTypermediaTessage tessage) : base(availability, tessage.GetType()) =>
            _endpoint = tessage.Endpoint;

         internal override bool IsSatisfied()
         {
            _isConnected = Router.HasLiveConnectionTo(_endpoint);
            return base.IsSatisfied();
         }

         protected override IReadOnlyList<TypermediaRoute> SelectUsableRoutes(IReadOnlyList<TypermediaRoute> liveRoutes) =>
            [..liveRoutes.Where(route => route.HandlerEndpointId == _endpoint)];

         internal override Exception CreateTimeoutException() =>
            _isConnected
               ? NoHandlerForTypermediaTypeException.FromConnectedAddressedEndpointWithoutHandler(TessageType, _endpoint, Timeout)
               : NoHandlerForTypermediaTypeException.FromDisconnectedAddressedEndpoint(TessageType, _endpoint, Timeout, isKnownHandler: KnownHandlerIds.Contains(_endpoint), IncompatibleEndpoints);
      }
   }
}
