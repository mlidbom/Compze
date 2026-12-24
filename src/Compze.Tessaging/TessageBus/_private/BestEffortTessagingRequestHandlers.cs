using Compze.Internals.Contracts;
using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.Threading.Tasks;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.TessageBus._private.TessageHandling.Dispatching;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;

namespace Compze.Tessaging.TessageBus._private;

static class BestEffortTessagingRequestHandlersRegistrar
{
   ///<summary>Registers the best-effort tier's request handling (<see cref="BestEffortTessagingRequestHandlers"/>), contributed to the<br/>
   /// endpoint's one transport server — the protocol registration supplies the server itself.</summary>
   public static IComponentRegistrar BestEffortTessagingRequestHandlers(this IComponentRegistrar registrar)
      => registrar.Register(BestEffortTeventDirectDispatcher.RegisterWith)
                  .Register(DeliveringPublisherInstances.RegisterWith)
                  .Register(_private.BestEffortTessagingRequestHandlers.RegisterWith);
}

///<summary>The best-effort tier's contribution to the endpoint's transport server, served identically over named pipes and TCP:<br/>
/// dispatches an arriving best-effort tevent directly to the endpoint's handlers (<see cref="BestEffortTeventDirectDispatcher"/> —<br/>
/// no inbox, no dedup, no retry), in its turn among the tevents of its publisher's instances (<see cref="DeliveringPublisherInstances"/>). The exactly-once request kinds are the exactly-once pipeline's own contribution<br/>
/// (<see cref="ExactlyOnceTessagingRequestHandlers"/>): on an endpoint that wires no inbox they have no handler, so an arriving<br/>
/// exactly-once tessage fails loud and stays undelivered on the sender — never silently downgraded.</summary>
class BestEffortTessagingRequestHandlers : ITransportRequestHandlerContribution
{
   public static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.ForSet<ITransportRequestHandlerContribution>()
                  .CreatedBy((BestEffortTeventDirectDispatcher dispatcher, DeliveringPublisherInstances deliveringPublisherInstances,
                              TessagingSerializer serializer, ITypeMap typeMap, ReceivedTessageTypes receivedTessageTypes,
                              ITessagesInFlightTracker tracker, EndpointConfiguration configuration)
                                => new BestEffortTessagingRequestHandlers(dispatcher, deliveringPublisherInstances, serializer, typeMap,
                                                                          receivedTessageTypes, tracker, configuration.Id)));

   public IReadOnlyDictionary<TransportRequestKind, TransportRequestHandler> RequestHandlers { get; }

   BestEffortTessagingRequestHandlers(BestEffortTeventDirectDispatcher dispatcher, DeliveringPublisherInstances deliveringPublisherInstances,
                                     TessagingSerializer serializer, ITypeMap typeMap, ReceivedTessageTypes receivedTessageTypes,
                                     ITessagesInFlightTracker tracker, EndpointId endpointId)
   {
      RequestHandlers = new Dictionary<TransportRequestKind, TransportRequestHandler>
      {
         [TransportRequestKind.BestEffortTevent] = DispatchDirectlyAsync
      };

      return;

      //The acknowledgement is written after the handlers have executed, so one-tessage-in-flight-per-destination preserves send order during handling.
      //A dropped tevent is acknowledged too: the publisher has nothing to do about it.
      async Task<string> DispatchDirectlyAsync(TransportRequest request, RemoteCallLifetime? _, CancellationToken endpointForcedStop)
      {
         receivedTessageTypes.AssertTessageTypeMapped(request);
         var tevent = new TransportTessage.Incoming(request.Body, request.PayloadTypeIdString, request.TessageId, typeMap, serializer);
         var publisher = request.Publisher._assert().NotNull();
         var sender = request.SenderPresence._assert().NotNull();
         tracker.EnqueuedForHandling(tevent, endpointId, handlingStep: null);
         try
         {
            await deliveringPublisherInstances.HandleInPublisherOrderAsync(publisher, sender, () => dispatcher.DispatchAsync(tevent, endpointForcedStop)).caf();
         }
         finally
         {
            tracker.HandlingEnded(tevent, endpointId, exception: null);
         }
         return "";
      }
   }
}
