using Compze.Contracts;
using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageBus._internal;

namespace Compze.Tessaging.TessageBus._private;

static class ExactlyOnceTessagingRequestHandlersRegistrar
{
   ///<summary>Registers the exactly-once pipeline's request handling (<see cref="ExactlyOnceTessagingRequestHandlers"/>),<br/>
   /// contributed to the endpoint's one transport server — the protocol registration supplies the server itself.</summary>
   public static IComponentRegistrar ExactlyOnceTessagingRequestHandlers(this IComponentRegistrar registrar)
      => registrar.Register(_private.ExactlyOnceTessagingRequestHandlers.RegisterWith);
}

///<summary>The exactly-once pipeline's contribution to the endpoint's transport server, served identically over named pipes and<br/>
/// TCP: receives arriving exactly-once tevents and tommands into the endpoint's <see cref="IInbox"/>, where they are persisted,<br/>
/// deduped, and handled transactionally. Wired by exactly-once Tessaging alongside the inbox itself; an endpoint without the<br/>
/// exactly-once pipeline serves these request kinds with no handler at all, failing an arriving exactly-once tessage loud.</summary>
class ExactlyOnceTessagingRequestHandlers : ITransportRequestHandlerContribution
{
   public static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.ForSet<ITransportRequestHandlerContribution>()
                  .CreatedBy((IInbox inbox, ITessagingSerializer serializer, ITypeMap typeMap, ReceivedTessageTypes receivedTessageTypes)
                                => new ExactlyOnceTessagingRequestHandlers(inbox, serializer, typeMap, receivedTessageTypes)));

   public IReadOnlyDictionary<TransportRequestKind, TransportRequestHandler> RequestHandlers { get; }

   ExactlyOnceTessagingRequestHandlers(IInbox inbox, ITessagingSerializer serializer, ITypeMap typeMap, ReceivedTessageTypes receivedTessageTypes)
   {
      RequestHandlers = new Dictionary<TransportRequestKind, TransportRequestHandler>
      {
         [TransportRequestKind.ExactlyOnceTevent] = ReceiveIntoInboxAsync,
         [TransportRequestKind.ExactlyOnceTommand] = ReceiveIntoInboxAsync,
         [TransportRequestKind.ExactlyOnceTessages] = ReceiveTogetherIntoInboxAsync
      };

      return;

      async Task<string> ReceiveIntoInboxAsync(TransportRequest request, RemoteCallLifetime? call, CancellationToken endpointForcedStop)
      {
         receivedTessageTypes.AssertThisEndpointMapsTheTypeOf(request);
         await inbox.ReceiveAsync(InComing(request)).caf();
         return "";
      }

      async Task<string> ReceiveTogetherIntoInboxAsync(TransportRequest request, RemoteCallLifetime? call, CancellationToken endpointForcedStop)
      {
         var tessages = request.ExactlyOnceTessages._assert().NotNull();
         foreach(var tessage in tessages) receivedTessageTypes.AssertThisEndpointMapsTheTypeOf(tessage);
         await inbox.ReceiveAsync([..tessages.Select(InComing)]).caf();
         return "";
      }

      TransportTessage.InComing InComing(TransportRequest request) =>
         new(request.Body, request.PayloadTypeIdString, request.TessageId, typeMap, serializer, request.DeliveryStreamPosition._assert().NotNull());
   }
}
