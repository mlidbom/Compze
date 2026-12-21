using System.Diagnostics;
using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.Threading.Tasks;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Typermedia._internal;

namespace Compze.Tessaging.Typermedia._private;

static class TypermediaTransportServerRegistrar
{
   ///<summary>Registers Typermedia's request handling (<see cref="TypermediaRequestHandlers"/>), contributed to the endpoint's one<br/>
   /// transport server — the protocol registration supplies the server itself.</summary>
   public static IComponentRegistrar TypermediaTransportServer(this IComponentRegistrar registrar)
      => registrar.Register(TypermediaRequestHandlers.RegisterWith);
}

///<summary>Typermedia's contribution to the endpoint's transport server: serves remote clients' tueries and tommands through the<br/>
/// <see cref="TypermediaHandlerExecutor"/> — served identically over named pipes and TCP. It also serves the synchronous calls to the<br/>
/// types the endpoint serves itself, on the calling thread (<see cref="ExecuteSynchronously"/>).</summary>
class TypermediaRequestHandlers : ITransportRequestHandlerContribution
{
   public static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.For<TypermediaRequestHandlers>()
                  .CreatedBy((EndpointId endpointId, TypermediaHandlerExecutor executor, TypermediaSerializer serializer, ITypeMap typeMap)
                                => new TypermediaRequestHandlers(endpointId, executor, serializer, typeMap)),
         Singleton.ForSet<ITransportRequestHandlerContribution>()
                  .CreatedBy((TypermediaRequestHandlers handlers) => handlers));

   readonly EndpointId _endpointId;
   readonly TypermediaHandlerExecutor _executor;
   readonly TypermediaSerializer _serializer;
   readonly ITypeMap _typeMap;

   public IReadOnlyDictionary<TransportRequestKind, TransportRequestHandler> RequestHandlers { get; }

   TypermediaRequestHandlers(EndpointId endpointId, TypermediaHandlerExecutor executor, TypermediaSerializer serializer, ITypeMap typeMap)
   {
      _endpointId = endpointId;
      _executor = executor;
      _serializer = serializer;
      _typeMap = typeMap;
      RequestHandlers = new Dictionary<TransportRequestKind, TransportRequestHandler>
      {
         [TransportRequestKind.TypermediaTuery] = async (request, call, _) =>
         {
            var tuery = Deserialize<ITuery<object>>(request);
            return PrepareResult(await _executor.ExecuteTueryAsync(tuery, call!).caf(), tuery.ResultType);
         },
         [TransportRequestKind.TypermediaTommandWithResult] = (request, call, _) =>
         {
            var tommand = Deserialize<IRemotableTypermediaTommand<object>>(request);
            return _executor.ExecuteTommandWithResultAsync(tommand, call!, result => PrepareResult(result, tommand.ResultType));
         },
         [TransportRequestKind.TypermediaVoidTommand] = async (request, call, _) =>
         {
            await _executor.ExecuteVoidTommandAsync(Deserialize<IRemotableTypermediaTommand>(request), call!).caf();
            return "";
         }
      };
   }

   ///<summary>Executes <paramref name="request"/> on the calling thread: the <see cref="SynchronousTransportRequestHandler"/> of a<br/>
   /// synchronous call to a type this endpoint serves itself.</summary>
   internal string ExecuteSynchronously(TransportRequest request, RemoteCallLifetime? call, CancellationToken endpointForcedStop)
   {
      switch(request.Kind)
      {
         case TransportRequestKind.TypermediaTuery:
            var tuery = Deserialize<ITuery<object>>(request);
            return PrepareResult(_executor.ExecuteTuery(tuery, call!), tuery.ResultType);
         case TransportRequestKind.TypermediaTommandWithResult:
            var tommand = Deserialize<IRemotableTypermediaTommand<object>>(request);
            return _executor.ExecuteTommandWithResult(tommand, call!, result => PrepareResult(result, tommand.ResultType));
         case TransportRequestKind.TypermediaVoidTommand:
            _executor.ExecuteVoidTommand(Deserialize<IRemotableTypermediaTommand>(request), call!);
            return "";
         default:
            throw new UnreachableException($"The loopback sends no {request.Kind} request.");
      }
   }

#pragma warning disable CA1031 // These two boundaries classify failures from consumer serializers and type maps by when they occurred.
   ///<summary>The tessage <paramref name="request"/> carries. The request is rejected, before any handler runs, if it can't be read as<br/>
   /// a <typeparamref name="T"/> or is addressed to another endpoint.</summary>
   T Deserialize<T>(TransportRequest request) where T : ITypermediaTessage
   {
      try
      {
         var tessage = _serializer.DeserializeTessage(_typeMap.GetId(request.PayloadTypeIdString).Type, request.Body);
         tessage.AssertExecutableBy(_endpointId);
         return tessage is T expected ? expected : throw new InvalidDataException($"The payload of {request.Kind} must implement {typeof(T).Name}.");
      }
      catch(Exception failure) { throw new TypermediaRequestRejectedException(failure); }
   }

   string PrepareResult(object result, Type resultType)
   {
      //todo: A result-bearing handler that returns null isn't rejected: the serializer writes null. Rejecting it here, naming the
      //   request and its declared result type, would keep absence an explicit case of the result type, as recommended on
      //   2026-12-02 with the design of Option<T> and unions. Not built.
      try
      {
         return _serializer.SerializeResult(result, resultType);
      }
      catch(Exception failure) { throw new TypermediaHandlerFailureException(failure, isRetryable: false); }
   }
#pragma warning restore CA1031
}
