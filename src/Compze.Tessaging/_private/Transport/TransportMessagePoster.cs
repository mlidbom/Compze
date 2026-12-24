using Compze.Internals.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport;

static class TransportMessagePosterRegistrar
{
   ///<summary>Registers the client side of the Tessaging transport (<see cref="TransportMessagePoster"/>), which runs on the<br/>
   /// endpoint transport client (<see cref="IEndpointTransportClient"/>) a protocol registration supplies.</summary>
   public static IComponentRegistrar TessagingTransportMessagePoster(this IComponentRegistrar registrar)
      => registrar.Register(TransportMessagePoster.RegisterWith);
}

///<summary>The client side of the Tessaging transport: posts a tessage to the receiving endpoint's inbox through the endpoint<br/>
/// transport client (<see cref="IEndpointTransportClient"/>) and awaits the acknowledgement written after the inbox has<br/>
/// registered the tessage — one implementation for every protocol, since the protocol difference lives entirely in the<br/>
/// transport client.</summary>
class TransportMessagePoster : ITransportMessagePoster
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<ITransportMessagePoster>()
                                     .CreatedBy((IEndpointTransportClient transportClient, EndpointInstance instance) => new TransportMessagePoster(transportClient, instance)));

   readonly IEndpointTransportClient _transportClient;
   readonly EndpointInstance _instance;

   TransportMessagePoster(IEndpointTransportClient transportClient, EndpointInstance instance)
   {
      _transportClient = transportClient;
      _instance = instance;
   }

   public async Task PostAsync(TransportTessage.Outgoing bestEffortTevent, EndpointAddress endPointAddress, CancellationToken cancellationToken)
   {
      Argument.Assert(bestEffortTevent.TessageTypeEnum == TransportTessageType.BestEffortTevent);
      await _transportClient.SendAsync(new TransportRequest(TransportRequestKind.BestEffortTevent, bestEffortTevent.TessageId, bestEffortTevent.Type, bestEffortTevent.Body, publisher: _instance),
                                       endPointAddress, cancellationToken).caf();
   }

   public async Task PostAsync(IReadOnlyList<(TransportTessage.Outgoing Tessage, long PredecessorSequenceNumber)> exactlyOnceTessages, EndpointAddress endPointAddress, CancellationToken cancellationToken) =>
      await _transportClient.SendAsync(new TransportRequest([..exactlyOnceTessages.Select(it => CreateExactlyOnceTessage(it.Tessage, it.PredecessorSequenceNumber))]), endPointAddress, cancellationToken).caf();

   ///<summary>The exactly-once tessage <paramref name="tessage"/> with its <see cref="DeliveryStreamPosition"/>: this endpoint is the<br/>
   /// stream's sender, the outbox's numbering assigned the sequence number, and the delivery stream the predecessor it declares,<br/>
   /// <paramref name="predecessorSequenceNumber"/>.</summary>
   TransportRequest.ExactlyOnceTessage CreateExactlyOnceTessage(TransportTessage.Outgoing tessage, long predecessorSequenceNumber)
   {
      Argument.Assert(tessage.TessageTypeEnum != TransportTessageType.BestEffortTevent);
      return new TransportRequest.ExactlyOnceTessage(tessage.TessageId, tessage.Type.CanonicalString, TransportRequest.GetPayloadTypeDescription(tessage.Type.Type), tessage.Body,
                                                     new DeliveryStreamPosition(_instance.Endpoint, tessage.DeliveryStreamSequenceNumber._assert().NotNull().Value, predecessorSequenceNumber));
   }
}
