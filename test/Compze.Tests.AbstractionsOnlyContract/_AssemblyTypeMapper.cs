using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tests.AbstractionsOnlyContract.AssemblyTypeMapper))]

namespace Compze.Tests.AbstractionsOnlyContract;

///<summary>The type identity of this contract's tessage types: an assembly declares exactly one mapper.</summary>
#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
      => map.Map<GreeterStartTuery>("0d4c8e21-7b36-4f9a-a5e2-3c91b07d6f48")
            .Map<GreeterStart>("e3a7f052-1c4d-48b9-9e60-5b28d1f7c3a9")
            .Map<GreetingTuery>("71c5b9e8-2f03-4a6d-b184-9d0e6a3f25c7")
            .Map<Greeting>("a826d3f1-5e97-4c02-8b4a-f61c0e9d7b53")
            .Map<IGreeterTevent>("770475a4-4492-4315-846f-8b071a95f139")
            .Map<IGreeterTevent.Greeted>("4f91b06c-d825-4e3a-97c1-28a5e7f0b6d4");
}
#pragma warning restore CA1812
