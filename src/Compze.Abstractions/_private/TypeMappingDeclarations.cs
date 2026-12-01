using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Abstractions._private.AssemblyTypeMapper))]

namespace Compze.Abstractions._private;

class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) => map.Map<EntityId>("ba8578e1-f907-4470-ba0e-9c7606996581");
}
