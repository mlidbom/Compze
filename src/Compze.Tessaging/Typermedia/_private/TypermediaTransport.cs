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

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, EndpointAddress address)
      => _requests.ResultFrom<TResult>(await SendAsync(TransportRequestKind.TypermediaTuery, tuery, address).caf());

   public async Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> command, EndpointAddress address)
      => _requests.ResultFrom<TResult>(await SendAsync(TransportRequestKind.TypermediaTommandWithResult, command, address).caf());

   public async Task PostAsync(IAtMostOnceTypermediaTommand command, EndpointAddress address)
      => await SendAsync(TransportRequestKind.TypermediaVoidTommand, command, address).caf();

   async Task<string> SendAsync(TransportRequestKind kind, ITypermediaTessage tessage, EndpointAddress address)
   {
      var request = _requests.RequestFor(kind, tessage);
      var lifetime = new RemoteCallLifetime(request.Deadline!.Value, CancellationToken.None);
      try
      {
         return await _transportClient.SendAsync(request, address, lifetime.Token).caf();
      }
      catch(RemoteCallCanceledException failure) when(failure.MayHaveExecuted)
      {
         throw new TessageOutcomeUnknownException("The call deadline expired after sending may have begun.", new TimeoutException());
      }
      catch(OperationCanceledException) when(lifetime.Token.IsCancellationRequested)
      {
         throw new TessageNotExecutedException("The call deadline expired before sending.", new TimeoutException());
      }
      catch(PeerExchangeFailedException failure)
      {
         throw failure.CallerException;
      }
      finally { await lifetime.DisposeAsync().caf(); }
   }
}
