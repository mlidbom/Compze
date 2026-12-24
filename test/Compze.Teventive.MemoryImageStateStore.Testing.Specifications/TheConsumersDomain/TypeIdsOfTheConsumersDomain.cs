using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Teventive.MemoryImageStateStore.Testing.Specifications.TheConsumersDomain.TypeIdsOfTheConsumersDomain))]

namespace Compze.Teventive.MemoryImageStateStore.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheConsumersDomain : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<Cat>("b7b3f665-47cf-4ab8-9a7d-c1a5fe3c9e38")
         .Map<CatTevent.Born>("b431b899-0911-420d-8733-ddfa6f2a846e")
         .MapOpenGeneric(typeof(CatTevent<>), "abb85cf6-708f-459b-bdaf-8e3acfa00060");
}
