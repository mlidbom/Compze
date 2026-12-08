using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson._private.Typermedia;

class SystemTextJsonTypermediaSerializer : ITypermediaSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;

   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>()
        .Register(CompzesSystemTextJsonSerializer.RegisterTheOneTheContainersSerializersShare)
        .Register(Singleton.For<ITypermediaSerializer>()
                           .CreatedBy((CompzesSystemTextJsonSerializer serializer) => new SystemTextJsonTypermediaSerializer(serializer)));

   SystemTextJsonTypermediaSerializer(CompzesSystemTextJsonSerializer serializer) => _serializer = serializer;

   public string SerializeTessage(ITypermediaTessage tessage) => _serializer.Serialize(tessage);
   public ITypermediaTessage DeserializeTessage(Type tessageType, string json) => (ITypermediaTessage)_serializer.Deserialize(tessageType, json);

   public string SerializeResult(object result, Type resultType) => _serializer.Serialize(result, resultType);
   public TResult DeserializeResult<TResult>(string json) where TResult : class => (TResult)_serializer.Deserialize(typeof(TResult), json);
}
