using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia.Client;
using Compze.Threading;

namespace Compze.Tessaging._private.HandlerAvailability;

static class HandlerAvailabilityRegistrar
{
   internal static IComponentRegistrar HandlerAvailability(this IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IHandlerAvailability>().CreatedBy(
            (ITessagingRouter router, IPeerRegistry peerRegistry, TessageHandlerMap handlerMap, HandlerAvailabilityTimeout timeout)
               => new HandlerAvailability(router, peerRegistry, handlerMap, timeout)));
}

#pragma warning disable CA1724 // Type name intentionally matches namespace concept
partial class HandlerAvailability : IHandlerAvailability
{
   readonly ITessagingRouter _router;
   readonly IPeerRegistry _peerRegistry;
   readonly TessageHandlerMap _handlerMap;
   readonly HandlerAvailabilityTimeout _timeout;

   internal HandlerAvailability(ITessagingRouter router, IPeerRegistry peerRegistry, TessageHandlerMap handlerMap, HandlerAvailabilityTimeout timeout)
   {
      _router = router;
      _peerRegistry = peerRegistry;
      _handlerMap = handlerMap;
      _timeout = timeout;
   }

   //Classify a timeout from the last evaluation. A new lookup could see a handler that connected
   //after the timeout. The router rechecks the condition on route and advertisement changes.
   //A lookup during shutdown fails immediately.
   public async Task<EndpointAddress> AwaitTypermediaHandlerAddressAsync(Type tessageType, CancellationToken cancellationToken)
   {
      var wait = new SingleLiveRouteWait(this, tessageType);
      return await _router.TryAwaitConnectionsOrPeerMemorySatisfyingAsync(wait.IsSatisfied, new WaitTimeout(_timeout.Duration), cancellationToken).caf()
                ? wait.Address
                : throw wait.CreateTimeoutException();
   }

   public EndpointAddress AwaitTypermediaHandlerAddress(Type tessageType, CancellationToken cancellationToken)
   {
      var wait = new SingleLiveRouteWait(this, tessageType);
      return _router.TryAwaitConnectionsOrPeerMemorySatisfying(wait.IsSatisfied, new WaitTimeout(_timeout.Duration), cancellationToken)
                ? wait.Address
                : throw wait.CreateTimeoutException();
   }

   ///<summary>Tracks the live routes to one typermedia handler for the duration of a send.<br/>
   /// The final snapshot determines which exception to report on timeout.</summary>
   sealed class SingleLiveRouteWait
   {
      readonly HandlerAvailability _availability;
      readonly Type _tessageType;
      IReadOnlyList<TypermediaRoute> _liveRoutes = [];
      IReadOnlyList<RegisteredEndpointOfAnotherProtocolVersion> _incompatibleEndpoints = [];

      internal SingleLiveRouteWait(HandlerAvailability availability, Type tessageType)
      {
         _availability = availability;
         _tessageType = tessageType;
      }

      internal bool IsSatisfied()
      {
         _incompatibleEndpoints = _availability._router.RegisteredEndpointsOfAnotherProtocolVersion;
         return (_liveRoutes = _availability._router.TypermediaRoutesFor(_tessageType)).Count == 1;
      }

      internal EndpointAddress Address => _liveRoutes[0].Address;

      internal Exception CreateTimeoutException() =>
         _liveRoutes.Count == 0
            ? NoHandlerForTypermediaTypeException.BecausePatienceIsExhausted(_tessageType, _availability._timeout.Duration, _availability._peerRegistry.GetHandlerIds(_tessageType), _incompatibleEndpoints)
            : MultipleHandlersForTypermediaTypeException.BecausePatienceIsExhausted(_tessageType, _availability._timeout.Duration, [.._liveRoutes.Select(route => route.HandlerEndpointId)]);
   }

   public EndpointId AwaitBindableReceiver(Type tommandType, CancellationToken cancellationToken)
   {
      var bind = new ReceiverBinding(this, tommandType);
      return bind.GetBoundReceiverId(_router.TryAwaitConnectionsOrPeerMemorySatisfying(bind.TryBind, new WaitTimeout(_timeout.Duration), cancellationToken));
   }

   public async Task<EndpointId> AwaitBindableReceiverAsync(Type tommandType, CancellationToken cancellationToken)
   {
      var bind = new ReceiverBinding(this, tommandType);
      return bind.GetBoundReceiverId(await _router.TryAwaitConnectionsOrPeerMemorySatisfyingAsync(bind.TryBind, new WaitTimeout(_timeout.Duration), cancellationToken).caf());
   }

   public async Task AwaitHandlersAsync(ReadinessTypes readinessTypes, TimeSpan? timeout, CancellationToken cancellationToken)
   {
      var effectiveTimeout = timeout ?? _timeout.Duration;
      List<Type> stillUnavailable = [];
      if(await _router.TryAwaitConnectionsOrPeerMemorySatisfyingAsync(
            () => (stillUnavailable = [..readinessTypes.Types.Where(tessageType => !IsHandlerAvailable(tessageType))]).Count == 0,
            new WaitTimeout(effectiveTimeout),
            cancellationToken).caf())
         return;

      throw new EndpointNotReadyException(
         $"The endpoint could still not reach a handler for every awaited type when its handler-availability timeout expired (waited {effectiveTimeout.TotalSeconds:0.###}s). Still unavailable: "
         + string.Join("; ", stillUnavailable.Select(DescribeHandlerUnavailability)));
   }

   ///<summary>A local handler, a bindable tommand receiver or exactly one live request/response route<br/>
   /// allows a send to proceed immediately. The outbox queues a tommand for a single known offline receiver.</summary>
   bool IsHandlerAvailable(Type tessageType) =>
      _handlerMap.HandlesTheSingleHandlerType(tessageType)
      || (tessageType.Is<IAtLeastOnceTommand>()
             ? _router.LiveConnectionToHandlerFor(tessageType) != null || _peerRegistry.GetHandlerIds(tessageType).Count == 1
             : _router.TypermediaRoutesFor(tessageType).Count == 1);

   string DescribeHandlerUnavailability(Type tessageType)
   {
      if(!tessageType.Is<IAtLeastOnceTommand>() && _router.TypermediaRoutesFor(tessageType) is { Count: > 1 } ambiguousRoutes)
         return $"{tessageType.GetFullNameCompilable()} (more than one connected endpoint advertises it: {string.Join(", ", ambiguousRoutes.Select(route => route.HandlerEndpointId))})";

      var knownHandlerIds = _peerRegistry.GetHandlerIds(tessageType);
      return knownHandlerIds.Count == 0
                ? $"{tessageType.GetFullNameCompilable()} (nothing this endpoint has ever discovered serves it)"
                : $"{tessageType.GetFullNameCompilable()} (known peers whose last-known advertisement serves it: {string.Join(", ", knownHandlerIds)}, none live)";
   }
}
