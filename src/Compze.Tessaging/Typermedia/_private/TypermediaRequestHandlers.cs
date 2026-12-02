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
/// <see cref="TypermediaHandlerExecutor"/> — served identically over named pipes and HTTP.</summary>
class TypermediaRequestHandlers : ITransportRequestHandlerContribution
{
   public static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(
         Singleton.ForSet<ITransportRequestHandlerContribution>()
                  .CreatedBy((TypermediaHandlerExecutor executor, ITypermediaSerializer serializer, ITypeMap typeMap)
                                => new TypermediaRequestHandlers(executor, serializer, typeMap)));

   public IReadOnlyDictionary<TransportRequestKind, Func<TransportRequest, RemoteCallLifetime?, Task<string>>> RequestHandlers { get; }

   TypermediaRequestHandlers(TypermediaHandlerExecutor executor, ITypermediaSerializer serializer, ITypeMap typeMap)
   {
      RequestHandlers = new Dictionary<TransportRequestKind, Func<TransportRequest, RemoteCallLifetime?, Task<string>>>
      {
         [TransportRequestKind.TypermediaTuery] = async (request, call) =>
         {
            var tuery = Deserialize<ITuery<object>>(request);
            return PrepareResult(await executor.ExecuteTueryAsync(tuery, call!).caf(), tuery.ResultType);
         },
         [TransportRequestKind.TypermediaTommandWithResult] = (request, call) =>
         {
            var tommand = Deserialize<IAtMostOnceTypermediaTommand<object>>(request);
            return executor.ExecuteTommandWithResultAsync(tommand, call!, result => PrepareResult(result, tommand.ResultType));
         },
         [TransportRequestKind.TypermediaVoidTommand] = async (request, call) =>
         {
            await executor.ExecuteVoidTommandAsync(Deserialize<IAtMostOnceTypermediaTommand>(request), call!).caf();
            return "";
         }
      };

      return;

#pragma warning disable CA1031 // These two boundaries classify failures from consumer serializers and type maps by when they occurred.
      T Deserialize<T>(TransportRequest request) where T : ITypermediaTessage
      {
         try
         {
            var tessage = serializer.DeserializeTessage(typeMap.GetId(request.PayloadTypeIdString).Type, request.Body);
            return tessage is T expected ? expected : throw new InvalidDataException($"The payload of {request.Kind} must implement {typeof(T).Name}.");
         }
         catch(Exception failure) { throw new TypermediaRequestRefused(failure); }
      }

      string PrepareResult(object result, Type resultType)
      {
         try
         {
            var payload = serializer.SerializeResult(result, resultType);
            TransportText.Utf8.GetByteCount(payload);
            return payload;
         }
         catch(Exception failure) { throw new TypermediaHandlerFailure(failure, retryHandler: false); }
      }
#pragma warning restore CA1031
   }
}
