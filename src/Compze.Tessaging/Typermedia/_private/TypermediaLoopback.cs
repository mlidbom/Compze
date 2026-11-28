using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia._internal;

namespace Compze.Tessaging.Typermedia._private;

///<summary>Executes the remotable tueries and at-most-once typermedia tommands that an endpoint serves itself, for its own<br/>
/// remotable navigator, exactly as another endpoint would execute them, only without the wire: the tessage is serialized into a<br/>
/// <see cref="TransportRequest"/>, dispatched through the endpoint's own <see cref="TransportRequestHandlerMap"/>, as its<br/>
/// transport server dispatches a request that arrived over the wire, and the result is deserialized from the response.</summary>
///<remarks>So a remotable API behaves the same wherever it is served: its caller gets copies of what the handler returned,<br/>
/// a handler's exception reaches the caller as the <see cref="TessageDispatchingFailedException"/> a remote caller gets, and<br/>
/// a resource that can't be serialized fails here too, not first when the API moves to another endpoint.</remarks>
class TypermediaLoopback
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<TypermediaLoopback>().CreatedBy(
            (TransportRequestHandlerMap requestHandlers, ITypermediaSerializer serializer, ITypeMap typeMap) => new TypermediaLoopback(requestHandlers, new TypermediaRequests(serializer, typeMap))));

   readonly TransportRequestHandlerMap _requestHandlers;
   readonly TypermediaRequests _requests;

   TypermediaLoopback(TransportRequestHandlerMap requestHandlers, TypermediaRequests requests)
   {
      _requestHandlers = requestHandlers;
      _requests = requests;
   }

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery)
      => _requests.ResultFrom<TResult>(await ExecuteAsync(TransportRequestKind.TypermediaTuery, tuery).caf());

   public async Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand)
      => _requests.ResultFrom<TResult>(await ExecuteAsync(TransportRequestKind.TypermediaTommandWithResult, tommand).caf());

   public async Task PostAsync(IAtMostOnceTypermediaTommand tommand)
      => await ExecuteAsync(TransportRequestKind.TypermediaVoidTommand, tommand).caf();

#pragma warning disable CA1031 //We catch all exceptions here to route them back to the caller, exactly as the transport servers do.
   async Task<string> ExecuteAsync(TransportRequestKind kind, ITypermediaTessage tessage)
   {
      var request = _requests.RequestFor(kind, tessage);
      try
      {
         return await _requestHandlers.HandleAsync(request).caf();
      }
      catch(Exception exception)
      {
         this.Log().Warning(exception, $"Exception handling {kind}");
         throw new TessageDispatchingFailedException($"""
                                                      Address:    this endpoint, through its loopback
                                                      Kind:       {request.Kind}
                                                      Type:       {request.PayloadTypeIdString}
                                                      Body:
                                                      {request.Body}

                                                      Exception Type: {exception.GetType().FullName}
                                                      Exception: {exception}
                                                      """);
      }
   }
#pragma warning restore CA1031
}
