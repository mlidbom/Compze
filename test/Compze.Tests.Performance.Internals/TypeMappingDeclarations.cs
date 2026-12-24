using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tests.Performance.Internals.AssemblyTypeMapper))]

namespace Compze.Tests.Performance.Internals;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
   {
      map.Map<Serialization.TestTevent>("7b513dd1-e697-4544-83c3-06c17819eaeb");
   }
}
