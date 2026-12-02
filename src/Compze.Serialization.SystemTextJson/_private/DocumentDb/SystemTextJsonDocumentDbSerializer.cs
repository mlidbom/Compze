using Compze.Abstractions.Serialization._internal;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._private.DocumentDb;

class SystemTextJsonDocumentDbSerializer : CompzesSystemTextJsonSerializer, IDocumentDbSerializer
{
   internal static IComponentRegistrar RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IDocumentDbSerializer>()
                                     .CreatedBy((ITypeMap typeMap) => new SystemTextJsonDocumentDbSerializer(typeMap)));

   SystemTextJsonDocumentDbSerializer(ITypeMap typeMap) : base(CompzesJsonSerializerOptions.For(typeMap)) {}
}
