using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._private.Transport;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using System.Text;
using Compze.Tessaging._internal.Transport;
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

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, RemoteCallLifetime call) where TResult : class
      => _requests.ResultFrom<TResult>(await ExecuteAsync(TransportRequestKind.TypermediaTuery, tuery, call).caf());

   public async Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand, RemoteCallLifetime call) where TResult : class
      => _requests.ResultFrom<TResult>(await ExecuteAsync(TransportRequestKind.TypermediaTommandWithResult, tommand, call).caf());

   public async Task PostAsync(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call)
      => await ExecuteAsync(TransportRequestKind.TypermediaVoidTommand, tommand, call).caf();

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery, RemoteCallLifetime call) where TResult : class => WaitedFor(GetAsync(tuery, call));

   public TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand, RemoteCallLifetime call) where TResult : class => WaitedFor(PostAsync(tommand, call));

   public void Post(IAtMostOnceTypermediaTommand tommand, RemoteCallLifetime call) => WaitedFor(ExecuteAsync(TransportRequestKind.TypermediaVoidTommand, tommand, call));

   ///<summary>What a synchronous call to a type this endpoint serves itself waits for: its execution here.</summary>
   static TResult WaitedFor<TResult>(Task<TResult> execution)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through ResultUnwrappingException, which VSTHRD002 can't see:
      //   the handler runs asynchronously in this process, so the call holds its thread and stalls while the thread pool is
      //   busy. A synchronous call to another endpoint needs no pool thread. Executing this endpoint's own handlers
      //   synchronously is part of topic 475f0f43cf5e4d8a8340058093a45a76 (Magnus, 2026-11-24).
      return execution.ResultUnwrappingException();
   }

   async Task<string> ExecuteAsync(TransportRequestKind kind, ITypermediaTessage tessage, RemoteCallLifetime call)
   {
      var request = _requests.RequestFor(kind, tessage, call.Deadline);
      call.Token.ThrowIfCancellationRequested();
      try { TransportText.ValidateRequest(request.Body, request.PayloadTypeIdString, request.PayloadTypeName); }
      catch(EncoderFallbackException cause)
      {
         throw new TessageNotExecutedException($"Could not encode loopback request {request.TessageId} ({request.PayloadTypeIdString}).", cause);
      }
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
            response = received.Encode(reply =>
            {
               TransportText.Utf8.GetByteCount(reply.Payload);
               TransportText.Utf8.GetByteCount(reply.FailureType);
               TransportText.Utf8.GetByteCount(reply.Detail);
               return reply;
            });
            return Task.CompletedTask;
         }, caller).caf();
         try { return response.ResultFor(request, "this endpoint, through its loopback"); }
         catch(PeerExchangeFailedException failure) { throw failure.CallerException; }
      }
   }

   static async Task<string> AwaitAnswerAsync(Task<string> answer, CancellationToken caller, CancellationToken forcedStop)
   {
      using var wait = CancellationTokenSource.CreateLinkedTokenSource(caller, forcedStop);
      return await answer.WaitAsync(wait.Token).caf();
   }

   static async Task ObserveCompletionAsync(Task completed) => await completed.caf(ConfigureAwaitOptions.SuppressThrowing);
}
