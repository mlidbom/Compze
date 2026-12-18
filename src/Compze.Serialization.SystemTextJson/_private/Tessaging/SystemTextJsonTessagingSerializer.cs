using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Serialization.SystemTextJson._private.Tessaging;

class SystemTextJsonTessagingSerializer : ITessagingSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;
   readonly CompzesSystemTextJsonSerializer _receivedTeventReader;

   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar
        .RequireMappedTypesFromAssemblyContaining<EntityId>()
        .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
        .RequireMappedTypesFromAssemblyContaining<ITessagingSerializer>()
        .Register(Singleton.For<ITessagingSerializer>()
                           .CreatedBy((ITypeMap typeMap) => new SystemTextJsonTessagingSerializer(typeMap)));

   internal SystemTextJsonTessagingSerializer(ITypeMap typeMap)
   {
      _serializer = new CompzesSystemTextJsonSerializer(typeMap);
      _receivedTeventReader = CompzesSystemTextJsonSerializer.SkippingUnknownMembers(typeMap);
   }

   public string SerializeTessage(ITessage tessage) => _serializer.Serialize(tessage);
   public ITessage DeserializeTessage(Type tessageType, string json) => (ITessage)_serializer.Deserialize(tessageType, json);
   public ITevent DeserializeReceivedTevent(Type teventType, string json) => (ITevent)_receivedTeventReader.Deserialize(teventType, json);
}
