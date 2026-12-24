using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.StoredFormats.Specifications.TheStoredTypes.TypeIdsOfTheStoredTypes))]

namespace Compze.StoredFormats.Specifications.TheStoredTypes;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheStoredTypes : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<OrderTevent.Placed>("f7380755-c209-4f46-b30c-a760d6b5cfc2")
         .Map<OrderTevent.LineAdded>("6935981f-abe8-49ef-a060-2d73c9ad7be4")
         .MapOpenGeneric(typeof(OrderTevent<>), "bf14d056-5ad9-4117-b164-017cc02ef388")
         .Map<OrderLine>("b9d058e1-dcf9-4657-9a1e-e4f38da826d0")
         .Map<ShipOrder>("1ae007dc-3e4e-4e6f-8871-cc7ca27cfd24")
         .Map<CarrierDelayed>("6b82d50c-253f-49b1-a6e7-550d4a7c3f29")
         .Map<OrderSummary>("86c9778c-d5f1-4fed-937d-711ccc201341");
}
