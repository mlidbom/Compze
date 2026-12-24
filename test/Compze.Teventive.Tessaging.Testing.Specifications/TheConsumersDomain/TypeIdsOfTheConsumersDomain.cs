using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Teventive.Tessaging.Testing.Specifications.TheConsumersDomain.TypeIdsOfTheConsumersDomain))]

namespace Compze.Teventive.Tessaging.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheConsumersDomain : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<AnimalTevent.Born>("0ddaaa9e-efbb-4c09-8635-c7a8f9aa1ac6")
         .Map<AnimalTevent.Named>("d8f416f9-9d61-4791-8ecf-0d81808e2f24")
         .MapOpenGeneric(typeof(AnimalTevent<>), "ba87b627-b093-4815-aadb-84500e2011d8")
         .MapOpenGeneric(typeof(CatTevent<>), "b839d415-1bcf-44e3-b100-9fb8622d8772");
}
