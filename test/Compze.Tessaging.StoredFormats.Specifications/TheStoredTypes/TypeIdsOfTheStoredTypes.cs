using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tessaging.StoredFormats.Specifications.TheStoredTypes.TypeIdsOfTheStoredTypes))]

namespace Compze.Tessaging.StoredFormats.Specifications.TheStoredTypes;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheStoredTypes : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<ShipOrder>("1ae007dc-3e4e-4e6f-8871-cc7ca27cfd24")
         .Map<CarrierDelayed>("6b82d50c-253f-49b1-a6e7-550d4a7c3f29");
}
