using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.TypeIdentifiers.Interning.Specifications.TypeIds))]

namespace Compze.TypeIdentifiers.Interning.Specifications;

///<summary>A type the specifications store the type id of: a deployment that declares this assembly stable-named writes its .NET name, and<br/>
/// one that maps the assembly's types writes the GUID <see cref="TypeIds"/> maps it to.</summary>
public class UserRegistered;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
///<summary>The type ids of this assembly's types.</summary>
sealed class TypeIds : IAssemblyTypeMapper
#pragma warning restore CA1812
{
   public void Map(IAssemblyTypeMappingRegistrar map) => map
     .Map<UserRegistered>("0f4f9a0e-3b2e-4c55-9d8a-6a1c2e7b5d43");
}
