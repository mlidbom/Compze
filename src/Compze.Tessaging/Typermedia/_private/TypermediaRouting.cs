using Compze.Tessaging._private.Transport;
using Compze.Tessaging._internal.Transport;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Engine.HandlerRegistration;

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
/// typermedia transport to the one endpoint whose advertisement handles the type. Every send to another endpoint is a waiting<br/>
/// send: a type with no live, unambiguous route right now waits, within the endpoint's handler-availability patience, for one to<br/>
/// appear before failing loud (see <see cref="IHandlerAvailability"/>).</summary>
class TypermediaRouting : ITypermediaRouting
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<ITypermediaRouting>().CreatedBy(
            (IHandlerAvailability handlerAvailability, ITypermediaTransport transport, TypermediaLoopback loopback, TessageHandlerRoster roster)
               => new TypermediaRouting(handlerAvailability, transport, loopback, roster)));

   readonly IHandlerAvailability _handlerAvailability;
   readonly ITypermediaTransport _transport;
   readonly TypermediaLoopback _loopback;
   readonly TessageHandlerRoster _roster;

   TypermediaRouting(IHandlerAvailability handlerAvailability, ITypermediaTransport transport, TypermediaLoopback loopback, TessageHandlerRoster roster)
   {
      _handlerAvailability = handlerAvailability;
      _transport = transport;
      _loopback = loopback;
      _roster = roster;
   }

   public async Task PostAsync(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call)
   {
      if(ThisEndpointServes(tommand))
         await _loopback.PostAsync(tommand, call).caf();
      else
         await _transport.PostAsync(tommand, await AddressOfTheOneEndpointServingAsync(tommand, call.Token).caf(), call).caf();
   }

   public async Task<TTommandResult> PostAsync<TTommandResult>(IAtMostOnceTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class =>
      ThisEndpointServes(typermediaTommand)
         ? await _loopback.PostAsync(typermediaTommand, call).caf()
         : await _transport.PostAsync(typermediaTommand, await AddressOfTheOneEndpointServingAsync(typermediaTommand, call.Token).caf(), call).caf();

   public async Task<TTueryResult> GetAsync<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class =>
      ThisEndpointServes(tuery)
         ? await _loopback.GetAsync(tuery, call).caf()
         : await _transport.GetAsync(tuery, await AddressOfTheOneEndpointServingAsync(tuery, call.Token).caf(), call).caf();

   public void Post(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call)
   {
      if(ThisEndpointServes(tommand))
         _loopback.Post(tommand, call);
      else
         _transport.Post(tommand, AddressOfTheOneEndpointServing(tommand, call.Token), call);
   }

   public TTommandResult Post<TTommandResult>(IAtMostOnceTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class =>
      ThisEndpointServes(typermediaTommand)
         ? _loopback.Post(typermediaTommand, call)
         : _transport.Post(typermediaTommand, AddressOfTheOneEndpointServing(typermediaTommand, call.Token), call);

   public TTueryResult Get<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class =>
      ThisEndpointServes(tuery)
         ? _loopback.Get(tuery, call)
         : _transport.Get(tuery, AddressOfTheOneEndpointServing(tuery, call.Token), call);

   bool ThisEndpointServes(ITypermediaTessage tessage) => _roster.HandlesTheSingleHandlerType(tessage.GetType());

   async Task<EndpointAddress> AddressOfTheOneEndpointServingAsync(ITypermediaTessage tessage, CancellationToken cancellationToken) =>
      await _handlerAvailability.AwaitAddressOfTypermediaHandlerForAsync(tessage.GetType(), cancellationToken).caf();

   EndpointAddress AddressOfTheOneEndpointServing(ITypermediaTessage tessage, CancellationToken cancellationToken) =>
      _handlerAvailability.AddressOfTypermediaHandlerFor(tessage.GetType(), cancellationToken);
}
