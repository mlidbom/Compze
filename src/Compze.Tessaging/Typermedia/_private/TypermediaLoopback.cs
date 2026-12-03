using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._private.Transport;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using System.Text;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia._internal;

namespace Compze.Tessaging.Typermedia._private;

///<summary>Executes the remotable tueries and at-most-once typermedia tommands that an endpoint serves itself, for its own<br/>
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
            (TransportRequestHandlerMap requestHandlers, TypermediaRequestHandlers typermediaRequestHandlers, TessageHandlerRoster roster, ITypermediaSerializer serializer, ITypeMap typeMap)
               => new TypermediaLoopback(requestHandlers, typermediaRequestHandlers, roster, new TypermediaRequests(serializer, typeMap))));

   readonly TransportRequestHandlerMap _requestHandlers;
   readonly TypermediaRequestHandlers _typermediaRequestHandlers;
   readonly TessageHandlerRoster _roster;
   readonly TypermediaRequests _requests;

   TypermediaLoopback(TransportRequestHandlerMap requestHandlers, TypermediaRequestHandlers typermediaRequestHandlers, TessageHandlerRoster roster, TypermediaRequests requests)
   {
      _requestHandlers = requestHandlers;
      _typermediaRequestHandlers = typermediaRequestHandlers;
      _roster = roster;
      _requests = requests;
   }

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, RemoteCallLifetime call) where TResult : class
      => _requests.ResultFrom<TResult>(await ExecuteAsync(TransportRequestKind.TypermediaTuery, tuery, call).caf());

   public async Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand, RemoteCallLifetime call) where TResult : class
      => _requests.ResultFrom<TResult>(await ExecuteAsync(TransportRequestKind.TypermediaTommandWithResult, tommand, call).caf());

   public async Task PostAsync(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call)
      => await ExecuteAsync(TransportRequestKind.TypermediaVoidTommand, tommand, call).caf();

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery, RemoteCallLifetime call) where TResult : class
   {
      SynchronousCall.Get.AssertItCanRunTheHandlerOf(tuery.GetType(), _roster.TueryHandlerOf(tuery.GetType()).IsSynchronous);
      return _requests.ResultFrom<TResult>(Execute(TransportRequestKind.TypermediaTuery, tuery, call));
   }

   public TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand, RemoteCallLifetime call) where TResult : class
   {
      SynchronousCall.Post.AssertItCanRunTheHandlerOf(tommand.GetType(), _roster.TommandHandlerWithResultOf(tommand.GetType()).IsSynchronous);
      return _requests.ResultFrom<TResult>(Execute(TransportRequestKind.TypermediaTommandWithResult, tommand, call));
   }

   public void Post(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call)
   {
      SynchronousCall.Post.AssertItCanRunTheHandlerOf(tommand.GetType(), _roster.VoidTommandHandlerOf(tommand.GetType()).IsSynchronous);
      Execute(TransportRequestKind.TypermediaVoidTommand, tommand, call);
   }

   ///<summary>Executes <paramref name="tessage"/> on the calling thread, as <see cref="ExecuteAsync"/> does on the thread pool.</summary>
   string Execute(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallLifetime call)
   {
      var request = RequestFor(kind, tessage, call);
      var caller = call.Token;
      var forcedStop = _requestHandlers.ForcedStop;
      var response = _requestHandlers.DispatchLoopback(request, _typermediaRequestHandlers.ExecuteSynchronously, caller);
      //A call that ended early ends as the asynchronous call does when its wait for the answer is cancelled, after it was submitted.
      if(response.Outcome != TransportOutcome.Success)
      {
         if(caller.IsCancellationRequested) throw new RemoteCallCanceledException(true, caller);
         if(forcedStop.IsCancellationRequested) throw new TessageOutcomeUnknownException("The endpoint forced stop after the loopback call was submitted.");
      }
      return ResultOf(response, request);
   }

   async Task<string> ExecuteAsync(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallLifetime call)
   {
      var request = RequestFor(kind, tessage, call);
      var caller = call.Token;
      var forcedStop = _requestHandlers.ForcedStop;
      var answer = ServeAsync();
      try
      {
         return await AwaitAnswerAsync(answer, caller, forcedStop).caf();
      }
      catch(OperationCanceledException) when(caller.IsCancellationRequested)
      {
         //The call was submitted to the same admission gate as a wire call. Keep observing the endpoint-owned
         //execution if the caller abandons it while the handler is still running.
         _ = ObserveCompletionAsync(answer);
         throw new RemoteCallCanceledException(true, caller);
      }
      catch(OperationCanceledException) when(forcedStop.IsCancellationRequested)
      {
         _ = ObserveCompletionAsync(answer);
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
         return ResultOf(response, request);
      }
   }

   ///<summary>The request that carries <paramref name="tessage"/>, refused before it is dispatched when <paramref name="call"/> has<br/>
   /// already ended or the request can't be encoded.</summary>
   TransportRequest RequestFor(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallLifetime call)
   {
      var request = _requests.RequestFor(kind, tessage, call.Deadline);
      call.Token.ThrowIfCancellationRequested();
      try { TransportText.ValidateRequest(request.Body, request.PayloadTypeIdString, request.PayloadTypeName); }
      catch(EncoderFallbackException cause)
      {
         throw new TessageNotExecutedException($"Could not encode loopback request {request.TessageId} ({request.PayloadTypeIdString}).", cause);
      }
      return request;
   }

   ///<summary>The result <paramref name="response"/> answers, as a remote caller gets it: its reply encoded as the wire encodes it,<br/>
   /// or the exception a remote caller gets.</summary>
   static string ResultOf(TransportResponse response, TransportRequest request)
   {
      var encoded = response.Encode(reply =>
      {
         TransportText.Utf8.GetByteCount(reply.Payload);
         TransportText.Utf8.GetByteCount(reply.FailureType);
         TransportText.Utf8.GetByteCount(reply.Detail);
         return reply;
      });
      try { return encoded.ResultFor(request, "this endpoint, through its loopback"); }
      catch(PeerExchangeFailedException failure) { throw failure.CallerException; }
   }

   static async Task<string> AwaitAnswerAsync(Task<string> answer, CancellationToken caller, CancellationToken forcedStop)
   {
      using var wait = CancellationTokenSource.CreateLinkedTokenSource(caller, forcedStop);
      return await answer.WaitAsync(wait.Token).caf();
   }

   static async Task ObserveCompletionAsync(Task completed) => await completed.caf(ConfigureAwaitOptions.SuppressThrowing);
}
