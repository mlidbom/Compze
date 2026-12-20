using Compze.TypeIdentifiers;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging.Typermedia._internal;

namespace Compze.Tessaging.Typermedia._private;

static class TypermediaTransportRegistrar
{
   ///<summary>Registers the client side of the Typermedia transport (<see cref="TypermediaTransport"/>) plus the<br/>
   /// endpoint-discovery query transport it discovers endpoints through — both run on the endpoint transport client<br/>
   /// (<see cref="IEndpointTransportClient"/>) that the endpoint's protocol declaration (or a client-only composition's<br/>
   /// transport-client registration) supplies.</summary>
   internal static IComponentRegistrar TypermediaTransport(this IComponentRegistrar registrar)
      => registrar.RegisterEndpointInformationQueryTransportIfMissing()
                  .Register(_private.TypermediaTransport.RegisterWith);
}

///<summary>The client side of the Typermedia transport: executes tueries and tommands against a remote endpoint through the<br/>
/// endpoint transport client (<see cref="IEndpointTransportClient"/>) — one implementation for every protocol, since the<br/>
/// protocol difference lives entirely in the transport client.</summary>
class TypermediaTransport : ITypermediaTransport
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<ITypermediaTransport>()
                                     .CreatedBy((IEndpointTransportClient transportClient, TypermediaSerializer serializer, ITypeMap typeMap) => new TypermediaTransport(transportClient, new TypermediaRequests(serializer, typeMap))));

   readonly IEndpointTransportClient _transportClient;
   readonly TypermediaRequests _requests;

   TypermediaTransport(IEndpointTransportClient transportClient, TypermediaRequests requests)
   {
      _transportClient = transportClient;
      _requests = requests;
   }

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address, RemoteCallLifetime call) where TResult : class
      => _requests.DeserializeResult<TResult>(await SendAsync(TransportRequestKind.TypermediaTuery, tuery, address, call).caf());

   public async Task<TResult> PostAsync<TResult>(IRemotableTypermediaTommand<TResult> command, EndpointAddress address, RemoteCallLifetime call) where TResult : class
      => _requests.DeserializeResult<TResult>(await SendAsync(TransportRequestKind.TypermediaTommandWithResult, command, address, call).caf());

   public async Task PostAsync(IRemotableTypermediaTommand command, EndpointAddress address, RemoteCallLifetime call)
      => await SendAsync(TransportRequestKind.TypermediaVoidTommand, command, address, call).caf();

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address, RemoteCallLifetime call) where TResult : class
      => _requests.DeserializeResult<TResult>(Send(TransportRequestKind.TypermediaTuery, tuery, address, call));

   public TResult Post<TResult>(IRemotableTypermediaTommand<TResult> command, EndpointAddress address, RemoteCallLifetime call) where TResult : class
      => _requests.DeserializeResult<TResult>(Send(TransportRequestKind.TypermediaTommandWithResult, command, address, call));

   public void Post(IRemotableTypermediaTommand command, EndpointAddress address, RemoteCallLifetime call)
      => Send(TransportRequestKind.TypermediaVoidTommand, command, address, call);

   async Task<string> SendAsync(TransportRequestKind kind, ITypermediaTessage tessage, EndpointAddress address, RemoteCallLifetime call)
   {
      var request = _requests.CreateRequest(kind, tessage, call.Budget);
      try
      {
         return await _transportClient.SendAsync(request, address, call.Token).caf();
      }
      catch(PeerExchangeFailedException failure)
      {
         throw failure.CallerException;
      }
   }

   string Send(TransportRequestKind kind, ITypermediaTessage tessage, EndpointAddress address, RemoteCallLifetime call)
   {
      var request = _requests.CreateRequest(kind, tessage, call.Budget);
      try
      {
         return _transportClient.Send(request, address, call.Token);
      }
      catch(PeerExchangeFailedException failure)
      {
         throw failure.CallerException;
      }
   }
}
