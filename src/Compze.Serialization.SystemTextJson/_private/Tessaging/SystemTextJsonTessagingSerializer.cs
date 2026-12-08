using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson._private.Tessaging;

class SystemTextJsonTessagingSerializer : ITessagingSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;

   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .RequireMappedTypesFromAssemblyContaining<ITessagingSerializer>()
        .Register(CompzesSystemTextJsonSerializer.RegisterTheOneTheContainersSerializersShare)
        .Register(Singleton.For<ITessagingSerializer>()
                           .CreatedBy((CompzesSystemTextJsonSerializer serializer) => new SystemTextJsonTessagingSerializer(serializer)));

   SystemTextJsonTessagingSerializer(CompzesSystemTextJsonSerializer serializer) => _serializer = serializer;

   public string SerializeTessage(ITessage tessage) => _serializer.Serialize(tessage);
   public ITessage DeserializeTessage(Type tessageType, string json) => (ITessage)_serializer.Deserialize(tessageType, json);
}
