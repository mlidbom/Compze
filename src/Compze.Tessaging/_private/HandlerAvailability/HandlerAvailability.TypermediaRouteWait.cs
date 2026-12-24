using System.Runtime.ExceptionServices;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia.Client;
using Compze.Threading.Tasks;

namespace Compze.Tessaging._private.HandlerAvailability;

partial class HandlerAvailability
{
   ///<summary>Tracks the live routes one typermedia tessage could travel, for the duration of its call. Each router update<br/>
   /// evaluates <see cref="IsSettled"/> again, until one route is found, the endpoint's stop ends the wait, or the<br/>
   /// handler-availability timeout expires.</summary>
   ///<remarks>The last evaluation determines which exception to report: a new lookup could see a handler that connected<br/>
   /// after the timeout. The router rechecks the condition on route and advertisement changes.</remarks>
   abstract class TypermediaRouteWait : ITypermediaRouteWait
   {
      internal static TypermediaRouteWait Create(HandlerAvailability availability, ITypermediaTessage tessage) =>
         tessage is IEndpointAddressedTypermediaTessage addressed
            ? new AddressedEndpointRouteWait(availability, addressed)
            : new SoleHandlerRouteWait(availability, tessage.GetType());

      readonly HandlerAvailability _availability;
      readonly HandlerAvailabilityTimeout.Countdown _timeout;
      bool _isRouterStopped;
      ///<summary>What the call failed with when it was last sent: to an endpoint that was stopping or couldn't be reached, or over a connection<br/>
      /// that was lost. Null until it has been sent in vain.</summary>
      PeerExchangeFailedException? _lastFailure;
      ///<summary>The <see cref="_lastFailure"/>, once the call itself fails with it: see <see cref="IsOver"/>.</summary>
      PeerExchangeFailedException? _finalFailure;

      protected TypermediaRouteWait(HandlerAvailability availability, Type tessageType)
      {
         _availability = availability;
         TessageType = tessageType;
         _timeout = availability._timeout.StartCountdown(availability._clock);
      }

      protected Type TessageType { get; }
      protected IReadOnlyList<TypermediaRoute> LiveRoutes { get; private set; } = [];
      protected IReadOnlyList<ProtocolIncompatibleEndpoint> IncompatibleEndpoints { get; private set; } = [];
      protected ITessagingRouter Router => _availability._router;

      ///<summary>The known peers whose last-known advertisement serves the tessage's type.</summary>
      protected IReadOnlyList<EndpointId> KnownHandlerIds => _availability._peerRegistry.GetHandlerIds(TessageType);

      public async Task<TypermediaRoute> AwaitRouteAsync(CancellationToken cancellationToken)
      {
         await Router.TryAwaitRoutingConditionAsync(IsOver, _timeout.Remaining, cancellationToken).caf();
         _timeout.Pause();
         return GetRouteOrThrow();
      }

      public TypermediaRoute AwaitRoute(CancellationToken cancellationToken)
      {
         Router.TryAwaitRoutingCondition(IsOver, _timeout.Remaining, cancellationToken);
         _timeout.Pause();
         return GetRouteOrThrow();
      }

      public void CloseRoute(TypermediaRoute route, PeerExchangeFailedException rejection)
      {
         _timeout.Resume();
         _lastFailure = rejection;
         Router.CloseTypermediaRoute(route);
      }

      public void SuspendRoute(TypermediaRoute route, PeerExchangeFailedException failure)
      {
         _timeout.CancelPause();
         _lastFailure = failure;
         Router.SuspendTypermediaRoute(route, failure);
      }

      public void ResumeAfterLostConnection(PeerExchangeFailedException lostConnection)
      {
         _timeout.Resume();
         _lastFailure = lostConnection;
      }

      ///<summary>Whether the wait has ended. A call that was sent in vain doesn't wait on once the stop of its own endpoint, which may be waiting<br/>
      /// for it, has been requested: it fails with what it last failed with.</summary>
      bool IsOver()
      {
         _finalFailure = Router.IsStopRequested ? _lastFailure : null;
         return _finalFailure != null || IsSettled();
      }

      ///<summary>Whether waiting longer can change nothing: the one route is found, or the router has stopped, so that no endpoint can<br/>
      /// connect any more.</summary>
      protected virtual bool IsSettled()
      {
         _isRouterStopped = Router.IsStopped;
         IncompatibleEndpoints = Router.ProtocolIncompatibleEndpoints;
         LiveRoutes = SelectUsableRoutes(Router.GetTypermediaRoutes(TessageType));
         return LiveRoutes.Count == 1 || _isRouterStopped;
      }

      ///<summary>Returns the one route, once the wait has ended, or throws an exception that says why there is none.</summary>
      TypermediaRoute GetRouteOrThrow()
      {
         if(_finalFailure != null) ExceptionDispatchInfo.Throw(_finalFailure);
         return LiveRoutes.Count == 1 ? LiveRoutes[0] : throw CreateException(_availability.GetWaitEndReason(_isRouterStopped));
      }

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

      protected override bool IsSettled()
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
