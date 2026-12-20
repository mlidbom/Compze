using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.Typermedia._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.TypeIdentifiers;
using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging._private.Transport;

///<summary>Everything the endpoint's transport server serves: the union of every communication style's contributed request<br/>
/// handlers (<see cref="ITransportRequestHandlerContribution"/>), plus the <see cref="TransportRequestKind.EndpointDiscoveryQuery"/><br/>
/// handler — which the map supplies itself, because every endpoint responds to discovery queries no matter what it speaks. One handler per<br/>
/// <see cref="TransportRequestKind"/>; the named-pipe and TCP transport servers both dispatch through this one map.</summary>
sealed class TransportRequestHandlerMap : IDisposable
{
   public static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.For<TransportRequestHandlerMap>()
                  .CreatedBy((EndpointInformationQueryExecutor endpointDiscoveryQueryExecutor, ITypeMap typeMap, IComponentSet<ITransportRequestHandlerContribution> contributions, TimeProvider clock)
                                => new TransportRequestHandlerMap(endpointDiscoveryQueryExecutor, typeMap, contributions, clock)));

   internal TimeProvider Clock { get; }
   readonly IReadOnlyDictionary<TransportRequestKind, TransportRequestHandler> _handlers;

   TransportRequestHandlerMap(EndpointInformationQueryExecutor endpointDiscoveryQueryExecutor, ITypeMap typeMap, IEnumerable<ITransportRequestHandlerContribution> contributions, TimeProvider clock)
   {
      Clock = clock;
      var handlers = new Dictionary<TransportRequestKind, TransportRequestHandler>
      {
         [TransportRequestKind.EndpointDiscoveryQuery] = CreateEndpointDiscoveryQueryHandler(endpointDiscoveryQueryExecutor, typeMap)
      };

      foreach(var contribution in contributions)
      {
         foreach(var (requestKind, handler) in contribution.RequestHandlers)
         {
            State.Assert(!handlers.ContainsKey(requestKind), $"Two contributions both claim to handle {requestKind} — every request kind has exactly one handler.");
            handlers.Add(requestKind, handler);
         }
      }

      _handlers = handlers;
      ForcedStop = _stopCalls.Token;
   }

   readonly RequestAdmission _remote = new();
   readonly RequestAdmission _loopback = new();
   readonly CancellationTokenSource _admissionClosed = new();
   readonly CancellationTokenSource _stopCalls = new();
   internal CancellationToken AdmissionClosed => _admissionClosed.Token;
   internal CancellationToken ForcedStop { get; }
   internal Task CancelAdmittedCallsAsync() => _stopCalls.CancelAsync();

   internal void CloseRemoteAdmission()
   {
      _remote.Close();
      _admissionClosed.Cancel();
   }

   internal Task AwaitRemoteExecutionsAsync() => _remote.AwaitDrainedAsync();

   internal void CloseLoopbackAdmission() => _loopback.Close();

   internal Task CloseLoopbackAndDrainAsync()
   {
      CloseLoopbackAdmission();
      return _loopback.AwaitDrainedAsync();
   }

   internal Task DispatchRemoteAsync(TransportRequest request, Func<TransportResponse, Task> reply, CancellationToken abandoned) =>
      DispatchAsync(_remote, request, reply, abandoned);

   internal Task DispatchLoopbackAsync(TransportRequest request, Func<TransportResponse, Task> reply, CancellationToken abandoned) =>
      DispatchAsync(_loopback, request, reply, abandoned);

   ///<summary>Executes <paramref name="request"/>, a synchronous call to a type this endpoint serves itself, on the calling thread with<br/>
   /// <paramref name="execute"/>: through the same admission as <see cref="DispatchLoopbackAsync"/>, so that stopping the endpoint<br/>
   /// drains it, with the same deadline, and returning the same responses.</summary>
   internal TransportResponse DispatchLoopback(TransportRequest request, SynchronousTransportRequestHandler execute, CancellationToken abandoned)
   {
      if(!_loopback.TryAdmit()) return TransportResponse.Stopping;
      try { return Execute(request, execute, abandoned); }
      finally { _loopback.FinishedExecution(); }
   }

   TransportResponse Execute(TransportRequest request, SynchronousTransportRequestHandler handler, CancellationToken abandoned)
   {
      if(request.Budget is { Expired: true }) return TransportResponse.Expired;
      try
      {
         if(request.Budget is not {} budget) return TransportResponse.Success(handler(request, null, ForcedStop));
         if(abandoned.IsCancellationRequested) return TransportResponse.Failure(TransportOutcome.RejectedBeforeExecution, "Cancelled", "Call abandoned before execution.");
         using var lifetime = RemoteCallLifetime.CreateForSynchronousExecution(budget, abandoned, _stopCalls.Token);
         try { return TransportResponse.Success(handler(request, lifetime, ForcedStop)); }
         catch(OperationCanceledException) when(lifetime.DeadlineExpired)
         {
            return TransportResponse.DeadlineExpiredDuringExecution();
         }
      }
#pragma warning disable CA1031 // An admitted request's failure is returned as a response, as in asynchronous dispatch.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         return CreateFailureResponse(request, exception);
      }
   }

   async Task DispatchAsync(RequestAdmission admission, TransportRequest request, Func<TransportResponse, Task> reply, CancellationToken abandoned)
   {
      if(!admission.TryAdmit())
      {
         await reply(TransportResponse.Stopping).caf();
         return;
      }

      Task writing;
      try
      {
         var response = admission == _loopback
                           ? await Task.Run(() => ExecuteAsync(request, abandoned), CancellationToken.None).caf()
                           : await ExecuteAsync(request, abandoned).caf();
         writing = reply(response);
      }
      finally { admission.FinishedExecution(); }

      //The transport owns the write to completion or disconnect. A suspended reader cannot hold the endpoint drain.
      await writing.caf();
   }

   async Task<TransportResponse> ExecuteAsync(TransportRequest request, CancellationToken abandoned)
   {
      if(request.Budget is { Expired: true }) return TransportResponse.Expired;
      if(!_handlers.TryGetValue(request.Kind, out var handler))
         return TransportResponse.Failure(TransportOutcome.RejectedBeforeExecution, "UnsupportedRequestKind", $"This endpoint does not serve {request.Kind}.");

      try
      {
         if(request.Budget is not {} budget) return TransportResponse.Success(await handler(request, null, ForcedStop).caf());
         if(abandoned.IsCancellationRequested) return TransportResponse.Failure(TransportOutcome.RejectedBeforeExecution, "Cancelled", "Call abandoned before execution.");
         var lifetime = RemoteCallLifetime.CreateForExecution(budget, abandoned, _stopCalls.Token);
         try { return TransportResponse.Success(await handler(request, lifetime, ForcedStop).caf()); }
         catch(OperationCanceledException) when(lifetime.DeadlineExpired)
         {
            return TransportResponse.DeadlineExpiredDuringExecution();
         }
         finally { await lifetime.DisposeAsync().caf(); }
      }
#pragma warning disable CA1031 // An admitted request's failure is returned to its caller.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         return CreateFailureResponse(request, exception);
      }
   }

   ///<summary>The response to an admitted request whose execution threw <paramref name="exception"/>: rejected before execution, the<br/>
   /// handler's failure, or, without proof of a handler outcome, that uncertainty.</summary>
   TransportResponse CreateFailureResponse(TransportRequest request, Exception exception)
   {
      switch(exception)
      {
         case TypermediaRequestRejectedException rejection:
            return TransportResponse.Failure(TransportOutcome.RejectedBeforeExecution, rejection.InnerException!);
         case TypermediaHandlerFailureException failure:
            return TransportResponse.Failure(TransportOutcome.HandlerFailed, failure.InnerException!);
         case TessageRejectedAwaitingPredecessorException rejection:
            return TransportResponse.RejectedAwaitingPredecessor(rejection.GetType().FullName!, rejection.ToString(), rejection.LastAdmittedSequenceNumber);
         case TessageRejectedByInboxException rejection:
            return TransportResponse.Failure(TransportOutcome.RejectedBeforeExecution, rejection);
         default:
            this.Log().Warning(exception, $"Exception serving {request.Kind}");
            return TransportResponse.Failure(TransportOutcome.OutcomeUnknown, exception);
      }
   }

   ///<summary>The server side of endpoint-discovery queries: deserializes the query from the fixed discovery format<br/>
   /// (<see cref="EndpointInformationQuerySerializer"/>), executes it, and serializes the result back.</summary>
   static TransportRequestHandler CreateEndpointDiscoveryQueryHandler(EndpointInformationQueryExecutor executor, ITypeMap typeMap) =>
      (request, _, _) =>
      {
         var queryType = typeMap.GetId(request.PayloadTypeIdString).Type;
         var query = EndpointInformationQuerySerializer.DeserializeQuery(queryType, request.Body);
         var result = executor.ExecuteQuery(query, request.SenderPresence);
         return Task.FromResult(EndpointInformationQuerySerializer.SerializeResult(result));
      };
   public void Dispose()
   {
      _admissionClosed.Dispose();
      _stopCalls.Dispose();
   }
}
