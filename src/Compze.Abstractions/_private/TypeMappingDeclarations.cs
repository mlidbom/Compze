using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Abstractions._private.AssemblyTypeMapper))]

namespace Compze.Abstractions._private;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) => map
     .Map<EntityId>("ba8578e1-f907-4470-ba0e-9c7606996581")
     .MapOpenGeneric(typeof(Option<>), "766aa375-6163-4342-af3c-11903131a993")
     .MapOpenGeneric(typeof(Option<>.Some), "73ca5e78-3e66-4c9f-8031-06dc9f7a903a")
     .MapOpenGeneric(typeof(Option<>.None), "ccf75945-5fbc-43dc-95a2-6206c7d80070");
}
