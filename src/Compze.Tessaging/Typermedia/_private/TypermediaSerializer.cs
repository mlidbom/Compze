using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Serialization.SystemTextJson._internal;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tessaging.Typermedia._private;

///<summary>The Typermedia feature's own serializer: the format of the Typermedia conversation — the tueries and tommands<br/>
/// (<see cref="ITypermediaTessage"/>) a client sends, and the results the serving endpoint returns.</summary>
///<remarks>Each conversation protocol serializes independently: Tessaging through <see cref="Compze.Tessaging.TessageBus._internal.TessagingSerializer"/>, and<br/>
/// endpoint discovery through its fixed framework-internal format. What must agree is the sender's and receiver's serializer per<br/>
/// protocol, across processes — not the protocols' serializers with each other.</remarks>
sealed class TypermediaSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;
   readonly CompzesSystemTextJsonSerializer _resultReader;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .Register(Singleton.For<TypermediaSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new TypermediaSerializer(typeMap)));

   TypermediaSerializer(ITypeMap typeMap)
   {
      _serializer = new CompzesSystemTextJsonSerializer(typeMap);
      _resultReader = CompzesSystemTextJsonSerializer.SkippingUnknownMembers(typeMap);
   }

   internal string SerializeTessage(ITypermediaTessage tessage) => _serializer.Serialize(tessage);
   internal ITypermediaTessage DeserializeTessage(Type tessageType, string json) => (ITypermediaTessage)_serializer.Deserialize(tessageType, json);

   internal string SerializeResult(object result, Type resultType) => _serializer.Serialize(result, resultType);
   internal TResult DeserializeResult<TResult>(string json) where TResult : class => _resultReader.Deserialize<TResult>(json);
}
