using System.Diagnostics;
using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._internal.Transport;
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
/// <see cref="TypermediaHandlerExecutor"/> — served identically over named pipes and HTTP. It also serves the synchronous calls to the<br/>
/// types the endpoint serves itself, on the calling thread (<see cref="ExecuteSynchronously"/>).</summary>
class TypermediaRequestHandlers : ITransportRequestHandlerContribution
{
   public static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.For<TypermediaRequestHandlers>()
                  .CreatedBy((TypermediaHandlerExecutor executor, ITypermediaSerializer serializer, ITypeMap typeMap)
                                => new TypermediaRequestHandlers(executor, serializer, typeMap)),
         Singleton.ForSet<ITransportRequestHandlerContribution>()
                  .CreatedBy((TypermediaRequestHandlers handlers) => handlers));

   readonly TypermediaHandlerExecutor _executor;
   readonly ITypermediaSerializer _serializer;
   readonly ITypeMap _typeMap;

   public IReadOnlyDictionary<TransportRequestKind, TransportRequestHandler> RequestHandlers { get; }

   TypermediaRequestHandlers(TypermediaHandlerExecutor executor, ITypermediaSerializer serializer, ITypeMap typeMap)
   {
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
            var tommand = Deserialize<IAtMostOnceTypermediaTommand<object>>(request);
            return _executor.ExecuteTommandWithResultAsync(tommand, call!, result => PrepareResult(result, tommand.ResultType));
         },
         [TransportRequestKind.TypermediaVoidTommand] = async (request, call, _) =>
         {
            await _executor.ExecuteVoidTommandAsync(Deserialize<IAtMostOnceTypermediaTommand>(request), call!).caf();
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
            var tommand = Deserialize<IAtMostOnceTypermediaTommand<object>>(request);
            return _executor.ExecuteTommandWithResult(tommand, call!, result => PrepareResult(result, tommand.ResultType));
         case TransportRequestKind.TypermediaVoidTommand:
            _executor.ExecuteVoidTommand(Deserialize<IAtMostOnceTypermediaTommand>(request), call!);
            return "";
         default:
            throw new UnreachableException($"The loopback sends no {request.Kind} request.");
      }
   }

#pragma warning disable CA1031 // These two boundaries classify failures from consumer serializers and type maps by when they occurred.
   T Deserialize<T>(TransportRequest request) where T : ITypermediaTessage
   {
      try
      {
         var tessage = _serializer.DeserializeTessage(_typeMap.GetId(request.PayloadTypeIdString).Type, request.Body);
         return tessage is T expected ? expected : throw new InvalidDataException($"The payload of {request.Kind} must implement {typeof(T).Name}.");
      }
      catch(Exception failure) { throw new TypermediaRequestRefused(failure); }
   }

   string PrepareResult(object result, Type resultType)
   {
      try
      {
         var payload = _serializer.SerializeResult(result, resultType);
         TransportText.Utf8.GetByteCount(payload);
         return payload;
      }
      catch(Exception failure) { throw new TypermediaHandlerFailure(failure, retryHandler: false); }
   }
#pragma warning restore CA1031
}
