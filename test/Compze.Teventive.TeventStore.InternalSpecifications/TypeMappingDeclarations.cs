using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Teventive.TeventStore.InternalSpecifications.AssemblyTypeMapper))]

namespace Compze.Teventive.TeventStore.InternalSpecifications;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) => map.Map<TeventStoreSerializerSpecification.TestTevent>("60c5ec86-b6e5-45e2-828e-8c912b1d1090");
}
