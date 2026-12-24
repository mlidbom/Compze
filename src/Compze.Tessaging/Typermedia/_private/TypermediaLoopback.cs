using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._private.Transport;
using Compze.Threading.Tasks;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia._private;

///<summary>Executes the remotable tueries and typermedia tommands that an endpoint serves itself, for its own<br/>
/// remotable navigator, exactly as another endpoint would execute them, only without the wire: the tessage is serialized into a<br/>
/// <see cref="TransportRequest"/>, dispatched through the endpoint's own <see cref="TransportRequestHandlerMap"/>, as its<br/>
/// transport server dispatches a request that arrived over the wire, and the result is deserialized from the response.</summary>
///<remarks>So a remotable API behaves the same wherever it is served: its caller gets copies of what the handler returned,<br/>
/// a handler's exception reaches the caller as the <see cref="TessageHandlerFailedException"/> a remote caller gets, and<br/>
/// a resource that can't be serialized fails here too, not first when the API moves to another endpoint.</remarks>
///<remarks>A synchronous call runs the handler on the calling thread, and so runs only a handler registered in its synchronous form:<br/>
/// waiting for an asynchronous one needs a free thread-pool thread, and stalls while the pool is busy. A caller that cancels it waits<br/>
/// for the handler to return, or to give up on its token, where an asynchronous call stops waiting at once.</remarks>
class TypermediaLoopback
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<TypermediaLoopback>().CreatedBy(
            (TransportRequestHandlerMap requestHandlers, TypermediaRequestHandlers typermediaRequestHandlers, TessageHandlerMap handlerMap, TypermediaSerializer serializer, ITypeMap typeMap)
               => new TypermediaLoopback(requestHandlers, typermediaRequestHandlers, handlerMap, new TypermediaRequests(serializer, typeMap))));

   readonly TransportRequestHandlerMap _requestHandlers;
   readonly TypermediaRequestHandlers _typermediaRequestHandlers;
   readonly TessageHandlerMap _handlerMap;
   readonly TypermediaRequests _requests;

   TypermediaLoopback(TransportRequestHandlerMap requestHandlers, TypermediaRequestHandlers typermediaRequestHandlers, TessageHandlerMap handlerMap, TypermediaRequests requests)
   {
      _requestHandlers = requestHandlers;
      _typermediaRequestHandlers = typermediaRequestHandlers;
      _handlerMap = handlerMap;
      _requests = requests;
   }

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, RemoteCallLifetime call) where TResult : class
      => _requests.DeserializeResult(tuery, await ExecuteAsync(TransportRequestKind.TypermediaTuery, tuery, call).caf());

   public async Task<TResult> PostAsync<TResult>(IRemotableTypermediaTommand<TResult> tommand, RemoteCallLifetime call) where TResult : class
      => _requests.DeserializeResult(tommand, await ExecuteAsync(TransportRequestKind.TypermediaTommandWithResult, tommand, call).caf());

   public async Task PostAsync(IRemotableTypermediaTommand tommand, RemoteCallLifetime call)
      => await ExecuteAsync(TransportRequestKind.TypermediaVoidTommand, tommand, call).caf();

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery, RemoteCallLifetime call) where TResult : class
   {
      SynchronousCall.Get.AssertSynchronousHandler(tuery.GetType(), _handlerMap.GetRegisteredTueryHandler(tuery.GetType()).IsSynchronous);
      return _requests.DeserializeResult(tuery, Execute(TransportRequestKind.TypermediaTuery, tuery, call));
   }

   public TResult Post<TResult>(IRemotableTypermediaTommand<TResult> tommand, RemoteCallLifetime call) where TResult : class
   {
      SynchronousCall.Post.AssertSynchronousHandler(tommand.GetType(), _handlerMap.IsTypermediaTommandHandlerWithResultSynchronous(tommand.GetType()));
      return _requests.DeserializeResult(tommand, Execute(TransportRequestKind.TypermediaTommandWithResult, tommand, call));
   }

   public void Post(IRemotableTypermediaTommand tommand, RemoteCallLifetime call)
   {
      SynchronousCall.Post.AssertSynchronousHandler(tommand.GetType(), _handlerMap.IsVoidTypermediaTommandHandlerSynchronous(tommand.GetType()));
      Execute(TransportRequestKind.TypermediaVoidTommand, tommand, call);
   }

   ///<summary>Executes <paramref name="tessage"/> on the calling thread, as <see cref="ExecuteAsync"/> does on the thread pool.</summary>
   string Execute(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallLifetime call)
   {
      var request = CreateRequest(kind, tessage, call);
      var caller = call.Token;
      var forcedStop = _requestHandlers.ForcedStop;
      var response = _requestHandlers.DispatchLoopback(request, _typermediaRequestHandlers.ExecuteSynchronously, caller);
      //A call that ended early ends as the asynchronous call does when its wait for the response is cancelled, after it was submitted.
      if(response.Outcome != TransportOutcome.Success)
      {
         if(caller.IsCancellationRequested) throw new RemoteCallCanceledException(true, caller);
         if(forcedStop.IsCancellationRequested) throw new TessageOutcomeUnknownException("The endpoint forced stop after the loopback call was submitted.");
      }
      return GetEncodedResult(response, request);
   }

   async Task<string> ExecuteAsync(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallLifetime call)
   {
      var request = CreateRequest(kind, tessage, call);
      var caller = call.Token;
      var forcedStop = _requestHandlers.ForcedStop;
      var responseTask = ServeAsync();
      try
      {
         return await AwaitResponseAsync(responseTask, caller, forcedStop).caf();
      }
      catch(OperationCanceledException) when(caller.IsCancellationRequested)
      {
         //The call was submitted to the same admission gate as a wire call. Continue observing the endpoint-owned
         //execution if the caller abandons it while the handler is still running.
         _ = ObserveCompletionAsync(responseTask);
         throw new RemoteCallCanceledException(true, caller);
      }
      catch(OperationCanceledException) when(forcedStop.IsCancellationRequested)
      {
         _ = ObserveCompletionAsync(responseTask);
         throw new TessageOutcomeUnknownException("The endpoint forced stop after the loopback call was submitted.");
      }

      async Task<string> ServeAsync()
      {
         TransportResponse response = null!;
         await _requestHandlers.DispatchLoopbackAsync(request, received =>
         {
            response = received;
            return Task.CompletedTask;
         }, caller).caf();
         return GetEncodedResult(response, request);
      }
   }

   ///<summary>The request that carries <paramref name="tessage"/>, rejected before it is dispatched when <paramref name="call"/> has<br/>
   /// already ended.</summary>
   TransportRequest CreateRequest(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallLifetime call)
   {
      var request = _requests.CreateRequest(kind, tessage, call.Budget);
      call.Token.ThrowIfCancellationRequested();
      return request;
   }

   ///<summary>The result returned by <paramref name="response"/>, as a remote caller gets it: its reply encoded as the wire encodes it,<br/>
   /// or the exception a remote caller gets.</summary>
   static string GetEncodedResult(TransportResponse response, TransportRequest request)
   {
      var encoded = response.Encode(reply =>
      {
         TransportText.Utf8.GetByteCount(reply.FailureType);
         TransportText.Utf8.GetByteCount(reply.Detail);
         TransportText.Utf8.GetByteCount(reply.FailureMessage ?? "");
         return reply;
      });
      try { return encoded.GetResult(request, "this endpoint, through its loopback"); }
      catch(PeerExchangeFailedException failure) { throw failure.CallerException; }
   }

   static async Task<string> AwaitResponseAsync(Task<string> responseTask, CancellationToken caller, CancellationToken forcedStop)
   {
      using var wait = CancellationTokenSource.CreateLinkedTokenSource(caller, forcedStop);
      return await responseTask.WaitAsync(wait.Token).caf();
   }

   static async Task ObserveCompletionAsync(Task completed) => await completed.caf(ConfigureAwaitOptions.SuppressThrowing);
}
