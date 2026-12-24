using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Teventive.TeventStore.Testing.Specifications.TheConsumersDomain.TypeIdsOfTheConsumersDomain))]

namespace Compze.Teventive.TeventStore.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheConsumersDomain : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<AnimalTevent.Born>("073b8cb5-6fd7-4a2a-bc89-977d41c0c198")
         .Map<AnimalTevent.Named>("267b9654-58f6-4d7d-9c85-c728e06d4151")
         .MapOpenGeneric(typeof(AnimalTevent<>), "f596ed4d-f1f2-4964-ba3f-8159359e9953")
         .MapOpenGeneric(typeof(CatTevent<>), "070d2d71-47ad-476f-bb04-1f741cec5c01");
}
