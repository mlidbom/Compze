using Compze.Contracts;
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
/// appear before failing loud (see <see cref="ITypermediaRouteWait"/>). A call that the other endpoint rejects because it is stopping,<br/>
/// or that finds no process at that endpoint's address any more, waits in the same way, for the endpoint's next process, and is then<br/>
/// sent again: it certainly wasn't executed.</summary>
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
         await SendToHandlerAsync(tommand, call, async address =>
         {
            await _transport.PostAsync(tommand, address, call).caf();
            return unit;
         }).caf();
   }

   public async Task<TTommandResult> PostAsync<TTommandResult>(IRemotableTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class =>
      IsExecutedHere(typermediaTommand)
         ? await _loopback.PostAsync(typermediaTommand, call).caf()
         : await SendToHandlerAsync(typermediaTommand, call, address => _transport.PostAsync(typermediaTommand, address, call)).caf();

   public async Task<TTueryResult> GetAsync<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class =>
      IsExecutedHere(tuery)
         ? await _loopback.GetAsync(tuery, call).caf()
         : await SendToHandlerAsync(tuery, call, address => _transport.GetAsync(tuery, address, call)).caf();

   public void Post(IRemotableTypermediaTommand tommand, RemoteCallLifetime call)
   {
      if(IsExecutedHere(tommand))
         _loopback.Post(tommand, call);
      else
         SendToHandler(tommand, call, address =>
         {
            _transport.Post(tommand, address, call);
            return unit;
         });
   }

   public TTommandResult Post<TTommandResult>(IRemotableTypermediaTommand<TTommandResult> typermediaTommand, RemoteCallLifetime call) where TTommandResult : class =>
      IsExecutedHere(typermediaTommand)
         ? _loopback.Post(typermediaTommand, call)
         : SendToHandler(typermediaTommand, call, address => _transport.Post(typermediaTommand, address, call));

   public TTueryResult Get<TTueryResult>(IRemotableTuery<TTueryResult> tuery, RemoteCallLifetime call) where TTueryResult : class =>
      IsExecutedHere(tuery)
         ? _loopback.Get(tuery, call)
         : SendToHandler(tuery, call, address => _transport.Get(tuery, address, call));

   ///<summary>Whether this endpoint is the one to execute <paramref name="tessage"/>: the endpoint it is addressed to, for an<br/>
   /// <see cref="IEndpointAddressedTypermediaTessage"/>, and otherwise any endpoint that serves its type.</summary>
   bool IsExecutedHere(ITypermediaTessage tessage)
   {
      var isServedHere = _handlerMap.HasTommandOrTueryHandler(tessage.GetType());
      if(tessage is not IEndpointAddressedTypermediaTessage addressed) return isServedHere;
      if(addressed.Endpoint != _endpointId) return false;
      return isServedHere ? true : throw NoHandlerForTypermediaTypeException.FromSendingEndpointWithoutHandler(tessage.GetType(), _endpointId);
   }

   ///<summary>Calls <paramref name="send"/> with the address of the endpoint that <paramref name="tessage"/> goes to, once it is connected, and again<br/>
   /// with that of its next process each time the endpoint rejects the call because it is stopping, or can't be reached. Only those<br/>
   /// two have the call sent again. Every other failure reaches the caller, such as a <see cref="TessageOutcomeUnknownException"/>, after<br/>
   /// which the endpoint may have executed the call.</summary>
   async Task<TResult> SendToHandlerAsync<TResult>(ITypermediaTessage tessage, RemoteCallLifetime call, Func<EndpointAddress, Task<TResult>> send)
   {
      var routeWait = _handlerAvailability.CreateTypermediaRouteWait(tessage);
      while(true)
      {
         var route = await routeWait.AwaitRouteAsync(call.Token).caf();
         try { return await send(route.Address).caf(); }
         catch(PeerExchangeFailedException rejection) when(rejection.IsPeerStopping) { routeWait.CloseRoute(route, rejection); }
         catch(PeerExchangeFailedException failure) when(failure.IsPeerUnreachable) { routeWait.SuspendRoute(route, failure); }
      }
   }

   ///<summary>The synchronous form of <see cref="SendToHandlerAsync"/>, for a synchronous call: it waits on the calling thread.</summary>
   TResult SendToHandler<TResult>(ITypermediaTessage tessage, RemoteCallLifetime call, Func<EndpointAddress, TResult> send)
   {
      var routeWait = _handlerAvailability.CreateTypermediaRouteWait(tessage);
      while(true)
      {
         var route = routeWait.AwaitRoute(call.Token);
         try { return send(route.Address); }
         catch(PeerExchangeFailedException rejection) when(rejection.IsPeerStopping) { routeWait.CloseRoute(route, rejection); }
         catch(PeerExchangeFailedException failure) when(failure.IsPeerUnreachable) { routeWait.SuspendRoute(route, failure); }
      }
   }
}
