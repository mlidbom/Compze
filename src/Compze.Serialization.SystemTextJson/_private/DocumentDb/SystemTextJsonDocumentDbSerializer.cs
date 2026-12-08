using Compze.Abstractions.Serialization._internal;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Serialization.SystemTextJson._private.DocumentDb;

class SystemTextJsonDocumentDbSerializer : IDocumentDbSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;

   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(CompzesSystemTextJsonSerializer.RegisterTheOneTheContainersSerializersShare)
                  .Register(Singleton.For<IDocumentDbSerializer>()
                                     .CreatedBy((CompzesSystemTextJsonSerializer serializer) => new SystemTextJsonDocumentDbSerializer(serializer)));

   SystemTextJsonDocumentDbSerializer(CompzesSystemTextJsonSerializer serializer) => _serializer = serializer;

   public string Serialize(object instance) => _serializer.Serialize(instance);
   public object Deserialize(Type type, string json) => _serializer.Deserialize(type, json);
}
