using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._private.Transport.Advertisement;

///<summary>Executes endpoint-discovery queries against a remote endpoint: serializes the query in the fixed discovery format<br/>
/// (<see cref="EndpointInformationQuerySerializer"/>) and sends it through the endpoint transport client — one implementation for every<br/>
/// protocol, since the protocol difference lives entirely in <see cref="IEndpointTransportClient"/>.</summary>
class EndpointInformationQueryTransport : IEndpointInformationQueryTransport
{
   readonly IEndpointTransportClient _transportClient;
   readonly ITypeMap _typeMap;

   internal EndpointInformationQueryTransport(IEndpointTransportClient transportClient, ITypeMap typeMap)
   {
      _transportClient = transportClient;
      _typeMap = typeMap;
   }

   public async Task<TResult> GetAsync<TResult>(ITuery<TResult> query, EndpointAddress address, CancellationToken cancellationToken = default) where TResult : class
   {
      var responseJson = await _transportClient.SendAsync(RequestFor(query), address, cancellationToken).caf();
      return EndpointInformationQuerySerializer.DeserializeResult<TResult>(responseJson);
   }

   public TResult Get<TResult>(ITuery<TResult> query, EndpointAddress address, CancellationToken cancellationToken = default) where TResult : class =>
      EndpointInformationQuerySerializer.DeserializeResult<TResult>(_transportClient.Send(RequestFor(query), address, cancellationToken));

   TransportRequest RequestFor<TResult>(ITuery<TResult> query) where TResult : class =>
      new(TransportRequestKind.EndpointDiscoveryQuery,
          TessageId.New(),
          _typeMap.GetId(query.GetType()),
          EndpointInformationQuerySerializer.SerializeQuery(query));
}
