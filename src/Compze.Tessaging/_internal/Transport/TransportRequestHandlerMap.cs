using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.Typermedia._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.TypeIdentifiers;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging._internal.Transport;

///<summary>Everything the endpoint's transport server serves: the union of every communication style's contributed request<br/>
/// handlers (<see cref="ITransportRequestHandlerContribution"/>), plus the <see cref="TransportRequestKind.EndpointDiscoveryQuery"/><br/>
/// handler — which the map supplies itself, because every endpoint answers discovery no matter what it speaks. One handler per<br/>
/// <see cref="TransportRequestKind"/>; the named-pipe and ASP.NET Core transport servers both dispatch through this one map.</summary>
sealed class TransportRequestHandlerMap : IDisposable
{
   public static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.For<TransportRequestHandlerMap>()
                  .CreatedBy((EndpointInformationQueryExecutor endpointDiscoveryQueryExecutor, ITypeMap typeMap, IComponentSet<ITransportRequestHandlerContribution> contributions)
                                => new TransportRequestHandlerMap(endpointDiscoveryQueryExecutor, typeMap, contributions)));

   readonly IReadOnlyDictionary<TransportRequestKind, Func<TransportRequest, RemoteCallLifetime?, Task<string>>> _handlers;

   TransportRequestHandlerMap(EndpointInformationQueryExecutor endpointDiscoveryQueryExecutor, ITypeMap typeMap, IEnumerable<ITransportRequestHandlerContribution> contributions)
   {
      var handlers = new Dictionary<TransportRequestKind, Func<TransportRequest, RemoteCallLifetime?, Task<string>>>
      {
         [TransportRequestKind.EndpointDiscoveryQuery] = EndpointDiscoveryQueryHandler(endpointDiscoveryQueryExecutor, typeMap)
      };

      foreach(var contribution in contributions)
      {
         foreach(var (requestKind, handler) in contribution.RequestHandlers)
         {
            State.Assert(!handlers.ContainsKey(requestKind), () => $"Two contributions both claim to handle {requestKind} — every request kind has exactly one handler.");
            handlers.Add(requestKind, handler);
         }
      }

      _handlers = handlers;
   }

   readonly RequestAdmission _remote = new();
   readonly RequestAdmission _loopback = new();
   readonly CancellationTokenSource _admissionClosed = new();
   readonly CancellationTokenSource _transportStopping = new();
   readonly CancellationTokenSource _stopCalls = new();
   internal CancellationToken AdmissionClosed => _admissionClosed.Token;
   internal CancellationToken ForcedStop => _stopCalls.Token;
   internal CancellationToken TransportStopping => _transportStopping.Token;
   internal Task CancelAdmittedCallsAsync() => _stopCalls.CancelAsync();
   internal Task EndTransportRepliesAsync() => _transportStopping.CancelAsync();

   internal void CloseRemoteAdmission()
   {
      _remote.Close();
      _admissionClosed.Cancel();
   }

   internal Task AwaitRemoteExecutionsAsync() => _remote.AwaitDrainedAsync();

   internal Task CloseLoopbackAndDrainAsync()
   {
      _loopback.Close();
      return _loopback.AwaitDrainedAsync();
   }

   internal Task DispatchRemoteAsync(TransportRequest request, Func<TransportResponse, Task> reply, CancellationToken abandoned) =>
      DispatchAsync(_remote, request, reply, abandoned);

   internal Task DispatchLoopbackAsync(TransportRequest request, Func<TransportResponse, Task> reply, CancellationToken abandoned) =>
      DispatchAsync(_loopback, request, reply, abandoned);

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
      if(request.Deadline?.Instant <= DateTimeOffset.UtcNow) return TransportResponse.Expired;
      if(!_handlers.TryGetValue(request.Kind, out var handler))
         return TransportResponse.Failure(TransportOutcome.RefusedBeforeExecution, "UnsupportedRequestKind", $"This endpoint does not serve {request.Kind}.");

      try
      {
         if(request.Deadline is not {} deadline) return TransportResponse.Success(await handler(request, null).caf());
         if(abandoned.IsCancellationRequested) return TransportResponse.Failure(TransportOutcome.RefusedBeforeExecution, "Cancelled", "Call abandoned before execution.");
         var lifetime = new RemoteCallLifetime(deadline, abandoned, _stopCalls.Token);
         try { return TransportResponse.Success(await handler(request, lifetime).caf()); }
         catch(OperationCanceledException) when(lifetime.DeadlineExpired)
         {
            return TransportResponse.DeadlineExpiredDuringExecution();
         }
         finally { await lifetime.DisposeAsync().caf(); }
      }
      catch(TypermediaHandlerNotRegistered missing)
      {
         return TransportResponse.Failure(TransportOutcome.RefusedBeforeExecution, missing.InnerException!);
      }
      catch(TypermediaHandlerFailure failure)
      {
         return TransportResponse.Failure(TransportOutcome.HandlerFailed, failure.InnerException!);
      }
      catch(TessageRefusedAwaitingItsPredecessorException refusal)
      {
         return TransportResponse.Failure(TransportOutcome.RefusedBeforeExecution, refusal);
      }
#pragma warning disable CA1031 // An admitted request failed without proof of a handler outcome. Report that uncertainty to its caller.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         this.Log().Warning(exception, $"Exception serving {request.Kind}");
         return TransportResponse.Failure(TransportOutcome.OutcomeUnknown, exception);
      }
   }

   ///<summary>The server side of endpoint-discovery queries: deserializes the query from the fixed discovery format<br/>
   /// (<see cref="EndpointInformationQuerySerializer"/>), executes it, and serializes the result back.</summary>
   static Func<TransportRequest, RemoteCallLifetime?, Task<string>> EndpointDiscoveryQueryHandler(EndpointInformationQueryExecutor executor, ITypeMap typeMap) =>
      (request, _) =>
      {
         var queryType = typeMap.GetId(request.PayloadTypeIdString).Type;
         var query = EndpointInformationQuerySerializer.DeserializeQuery(queryType, request.Body);
         var result = executor.ExecuteQuery(query);
         return Task.FromResult(EndpointInformationQuerySerializer.SerializeResult(result));
      };
   public void Dispose()
   {
      _transportStopping.Dispose();
      _admissionClosed.Dispose();
      _stopCalls.Dispose();
   }
}
