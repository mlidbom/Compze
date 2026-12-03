using Compze.TypeIdentifiers;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Typermedia._internal;

using Compze.Tessaging._internal.Transport.Advertisement;

namespace Compze.Tessaging.Typermedia._private;

static class TypermediaTransportRegistrar
{
   ///<summary>Registers the client side of the Typermedia transport (<see cref="TypermediaTransport"/>) plus the<br/>
   /// endpoint-discovery query transport it discovers endpoints through — both run on the endpoint transport client<br/>
   /// (<see cref="IEndpointTransportClient"/>) that the endpoint's protocol declaration (or a client-only composition's<br/>
   /// transport-client registration) supplies.</summary>
   internal static IComponentRegistrar TypermediaTransport(this IComponentRegistrar registrar)
      => registrar.EndpointInformationQueryTransportIfNotRegistered()
                  .Register(_private.TypermediaTransport.RegisterWith);
}

///<summary>The client side of the Typermedia transport: executes tueries and tommands against a remote endpoint through the<br/>
/// endpoint transport client (<see cref="IEndpointTransportClient"/>) — one implementation for every protocol, since the<br/>
/// protocol difference lives entirely in the transport client.</summary>
class TypermediaTransport : ITypermediaTransport
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<ITypermediaTransport>()
                                     .CreatedBy((IEndpointTransportClient transportClient, ITypermediaSerializer serializer, ITypeMap typeMap) => new TypermediaTransport(transportClient, new TypermediaRequests(serializer, typeMap))));

   readonly IEndpointTransportClient _transportClient;
   readonly TypermediaRequests _requests;

   TypermediaTransport(IEndpointTransportClient transportClient, TypermediaRequests requests)
   {
      _transportClient = transportClient;
      _requests = requests;
   }

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address, RemoteCallLifetime call) where TResult : class
      => _requests.ResultFrom<TResult>(await SendAsync(TransportRequestKind.TypermediaTuery, tuery, address, call).caf());

   public async Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> command, EndpointAddress address, RemoteCallLifetime call) where TResult : class
      => _requests.ResultFrom<TResult>(await SendAsync(TransportRequestKind.TypermediaTommandWithResult, command, address, call).caf());

   public async Task PostAsync(IAtMostOnceTypermediaTommand command, EndpointAddress address, RemoteCallLifetime call)
      => await SendAsync(TransportRequestKind.TypermediaVoidTommand, command, address, call).caf();

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address, RemoteCallLifetime call) where TResult : class
      => _requests.ResultFrom<TResult>(Send(TransportRequestKind.TypermediaTuery, tuery, address, call));

   public TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> command, EndpointAddress address, RemoteCallLifetime call) where TResult : class
      => _requests.ResultFrom<TResult>(Send(TransportRequestKind.TypermediaTommandWithResult, command, address, call));

   public void Post(IAtMostOnceTypermediaTommand command, EndpointAddress address, RemoteCallLifetime call)
      => Send(TransportRequestKind.TypermediaVoidTommand, command, address, call);

   async Task<string> SendAsync(TransportRequestKind kind, ITypermediaTessage tessage, EndpointAddress address, RemoteCallLifetime call)
   {
      var request = _requests.RequestFor(kind, tessage, call.Deadline);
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
      var request = _requests.RequestFor(kind, tessage, call.Deadline);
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
