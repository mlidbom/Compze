using Compze.Contracts;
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

   public async Task<EndpointAddress> AwaitTypermediaHandlerAddressAsync(ITypermediaTessage tessage, CancellationToken cancellationToken)
   {
      var wait = TypermediaRouteWait.Create(this, tessage);
      await _router.TryAwaitRoutingConditionAsync(wait.IsSettled, new WaitTimeout(_timeout.Duration), cancellationToken).caf();
      return wait.GetAddressOrThrow();
   }

   public EndpointAddress AwaitTypermediaHandlerAddress(ITypermediaTessage tessage, CancellationToken cancellationToken)
   {
      var wait = TypermediaRouteWait.Create(this, tessage);
      _router.TryAwaitRoutingCondition(wait.IsSettled, new WaitTimeout(_timeout.Duration), cancellationToken);
      return wait.GetAddressOrThrow();
   }

   public EndpointId AwaitBindableReceiver(Type tommandType, CancellationToken cancellationToken)
   {
      var binding = new ReceiverBinding(this, tommandType);
      _router.TryAwaitRoutingCondition(binding.IsSettled, new WaitTimeout(_timeout.Duration), cancellationToken);
      return binding.GetReceiverIdOrThrow();
   }

   public async Task<EndpointId> AwaitBindableReceiverAsync(Type tommandType, CancellationToken cancellationToken)
   {
      var binding = new ReceiverBinding(this, tommandType);
      await _router.TryAwaitRoutingConditionAsync(binding.IsSettled, new WaitTimeout(_timeout.Duration), cancellationToken).caf();
      return binding.GetReceiverIdOrThrow();
   }

   HandlerWaitEndReason GetWaitEndReason(bool isRouterStopped) => isRouterStopped ? HandlerWaitEndReason.EndpointStop : HandlerWaitEndReason.FromTimeout(_timeout.Duration);

   public async Task AwaitHandlersAsync(ReadinessTypes readinessTypes, TimeSpan? timeout, CancellationToken cancellationToken)
   {
      var effectiveTimeout = timeout ?? _timeout.Duration;
      List<Type> stillUnavailable = [];
      if(await _router.TryAwaitRoutingConditionAsync(
            () => (stillUnavailable = [..readinessTypes.Types.Where(tessageType => !IsHandlerAvailable(tessageType))]).Count == 0,
            new WaitTimeout(effectiveTimeout),
            cancellationToken).caf())
         return;

      throw new EndpointNotReadyException(
         $"The endpoint could still not reach a handler for every awaited type when its handler-availability timeout expired (waited {effectiveTimeout.TotalSeconds:0.###}s). Still unavailable: "
         + string.Join("; ", stillUnavailable.Select(DescribeHandlerUnavailability)));
   }

   ///<summary>A local handler, a bindable tommand receiver or an unambiguous live request/response route<br/>
   /// allows a send to proceed immediately. The outbox queues a tommand for a single known offline receiver.</summary>
   bool IsHandlerAvailable(Type tessageType) =>
      _handlerMap.HasTommandOrTueryHandler(tessageType) || IsRemoteHandlerAvailable(tessageType);

   bool IsRemoteHandlerAvailable(Type tessageType)
   {
      State.Assert(!_router.IsStopped, () => "The endpoint is stopping, so it discovers no other endpoint any more: a wait for its readiness ends here.");
      return tessageType.Is<IAtLeastOnceTommand>()
                ? HasBindableReceiver(tessageType)
                : HasUnambiguousTypermediaRoute(tessageType);
   }

   bool HasBindableReceiver(Type tommandType) => _router.FindLiveHandlerConnection(tommandType) != null || _peerRegistry.GetHandlerIds(tommandType).Count == 1;

   ///<summary>A typermedia tessage routed by its type needs exactly one live route. The type of an<br/>
   /// <see cref="IEndpointAddressedTypermediaTessage"/> can have many, since each tessage names the endpoint it goes to.</summary>
   bool HasUnambiguousTypermediaRoute(Type tessageType)
   {
      var liveRouteCount = _router.GetTypermediaRoutes(tessageType).Count;
      return tessageType.Is<IEndpointAddressedTypermediaTessage>() ? liveRouteCount > 0 : liveRouteCount == 1;
   }

   string DescribeHandlerUnavailability(Type tessageType)
   {
      if(!tessageType.Is<IAtLeastOnceTommand>() && _router.GetTypermediaRoutes(tessageType) is { Count: > 1 } ambiguousRoutes)
         return $"{tessageType.GetFullNameCompilable()} (more than one connected endpoint advertises it: {string.Join(", ", ambiguousRoutes.Select(route => route.HandlerEndpointId))})";

      var knownHandlerIds = _peerRegistry.GetHandlerIds(tessageType);
      return knownHandlerIds.Count == 0
                ? $"{tessageType.GetFullNameCompilable()} (nothing this endpoint has ever discovered serves it)"
                : $"{tessageType.GetFullNameCompilable()} (known peers whose last-known advertisement serves it: {string.Join(", ", knownHandlerIds)}, none live)";
   }
}
