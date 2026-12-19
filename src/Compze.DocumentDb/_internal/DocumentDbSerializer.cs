using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Serialization.SystemTextJson._internal;
using Compze.TypeIdentifiers;

namespace Compze.DocumentDb._internal;

///<summary>The document db's serializer: what it writes of each document it keeps, and reads back.</summary>
sealed class DocumentDbSerializer
{
   readonly CompzesSystemTextJsonSerializer _serializer;

   internal static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<DocumentDbSerializer>()
                                     .CreatedBy((ITypeMap typeMap) => new DocumentDbSerializer(typeMap)));

   internal DocumentDbSerializer(ITypeMap typeMap) => _serializer = new CompzesSystemTextJsonSerializer(typeMap);

   internal string Serialize(object document) => _serializer.Serialize(document);
   internal object Deserialize(Type type, string json) => _serializer.Deserialize(type, json);
}
