using Compze.Tessaging._private.Transport;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Typermedia.Client;

namespace Compze.Tessaging.Typermedia._private;

static class TypermediaRoutingRegistrar
{
   internal static IComponentRegistrar TypermediaRouting(this IComponentRegistrar registrar)
      => registrar.Register(TypermediaLoopback.RegisterWith)
                  .Register(_private.TypermediaRouting.RegisterWith);
}

///<summary>An endpoint's <see cref="ITypermediaRouting"/>: a typermedia tessage whose type the endpoint serves itself is executed<br/>
/// here, through the <see cref="TypermediaLoopback"/>, even when another endpoint serves the type too. Every other one routes<br/>
/// through the endpoint's one router — the same router, connections, and discovery every tessage kind rides — and travels on the<br/>
/// typermedia transport to the one endpoint whose advertisement handles the type. An<br/>
/// <see cref="IEndpointAddressedTypermediaTessage"/> goes to the endpoint it is addressed to and to no other, whichever endpoints<br/>
/// serve its type, this one included. Every send to another endpoint is a waiting<br/>
/// send: a type with no live, unambiguous route right now waits, within the endpoint's handler-availability timeout, for one to<br/>
/// appear before failing loud (see <see cref="IHandlerAvailability"/>).</summary>
class TypermediaRouting : ITypermediaRouting
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<ITypermediaRouting>().CreatedBy(
            (EndpointId endpointId, IHandlerAvailability handlerAvailability, ITypermediaTransport transport, TypermediaLoopback loopback, TessageHandlerMap handlerMap)
               => new TypermediaRouting(endpointId, handlerAvailability, transport, loopback, handlerMap)));

   readonly EndpointId _endpointId;
   readonly IHandlerAvailability _handlerAvailability;
   readonly ITypermediaTransport _transport;
   readonly TypermediaLoopback _loopback;
   readonly TessageHandlerMap _handlerMap;

   TypermediaRouting(EndpointId endpointId, IHandlerAvailability handlerAvailability, ITypermediaTransport transport, TypermediaLoopback loopback, TessageHandlerMap handlerMap)
   {
      _endpointId = endpointId;
      _handlerAvailability = handlerAvailability;
      _transport = transport;
      _loopback = loopback;
      _handlerMap = handlerMap;
   }

   public async Task PostAsync(IRemotableTypermediaTommand tommand, RemoteCallLifetime call)
   {
      if(IsExecutedHere(tommand))
         await _loopback.PostAsync(tommand, call).caf();
      else
         await _transport.PostAsync(tommand, await AwaitSingleHandlerAddressAsync(tommand, call.Token).caf(), call).caf();
   }

   public async Task<TTommandResult> PostAsync<TTommandResult>(IRemotableTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class =>
      IsExecutedHere(typermediaTommand)
         ? await _loopback.PostAsync(typermediaTommand, call).caf()
         : await _transport.PostAsync(typermediaTommand, await AwaitSingleHandlerAddressAsync(typermediaTommand, call.Token).caf(), call).caf();

   public async Task<TTueryResult> GetAsync<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class =>
      IsExecutedHere(tuery)
         ? await _loopback.GetAsync(tuery, call).caf()
         : await _transport.GetAsync(tuery, await AwaitSingleHandlerAddressAsync(tuery, call.Token).caf(), call).caf();

   public void Post(IRemotableTypermediaTommand tommand, RemoteCallLifetime call)
   {
      if(IsExecutedHere(tommand))
         _loopback.Post(tommand, call);
      else
         _transport.Post(tommand, AwaitSingleHandlerAddress(tommand, call.Token), call);
   }

   public TTommandResult Post<TTommandResult>(IRemotableTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class =>
      IsExecutedHere(typermediaTommand)
         ? _loopback.Post(typermediaTommand, call)
         : _transport.Post(typermediaTommand, AwaitSingleHandlerAddress(typermediaTommand, call.Token), call);

   public TTueryResult Get<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class =>
      IsExecutedHere(tuery)
         ? _loopback.Get(tuery, call)
         : _transport.Get(tuery, AwaitSingleHandlerAddress(tuery, call.Token), call);

   ///<summary>Whether this endpoint is the one to execute <paramref name="tessage"/>: the endpoint it is addressed to, for an<br/>
   /// <see cref="IEndpointAddressedTypermediaTessage"/>, and otherwise any endpoint that serves its type.</summary>
   bool IsExecutedHere(ITypermediaTessage tessage)
   {
      var isServedHere = _handlerMap.HasTommandOrTueryHandler(tessage.GetType());
      if(tessage is not IEndpointAddressedTypermediaTessage addressed) return isServedHere;
      if(addressed.Endpoint != _endpointId) return false;
      return isServedHere ? true : throw NoHandlerForTypermediaTypeException.FromSendingEndpointWithoutHandler(tessage.GetType(), _endpointId);
   }

   async Task<EndpointAddress> AwaitSingleHandlerAddressAsync(ITypermediaTessage tessage, CancellationToken cancellationToken) =>
      await _handlerAvailability.AwaitTypermediaHandlerAddressAsync(tessage, cancellationToken).caf();

   EndpointAddress AwaitSingleHandlerAddress(ITypermediaTessage tessage, CancellationToken cancellationToken) =>
      _handlerAvailability.AwaitTypermediaHandlerAddress(tessage, cancellationToken);
}
