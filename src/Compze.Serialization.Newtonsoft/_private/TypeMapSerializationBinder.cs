using Compze.TypeIdentifiers;
using Newtonsoft.Json.Serialization;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Has Newtonsoft write the <c>$type</c> of a polymorphic value as the <see cref="TypeId"/> the <see cref="ITypeMap"/> gives its type, never<br/>
/// its .NET name, and find the type of a <c>$type</c> it reads through the type map: so that a consumer's types can be renamed and moved<br/>
/// without breaking what was stored or sent.</summary>
///<remarks>A <see cref="TypeId.CanonicalString"/> has the form Newtonsoft writes after <c>$type</c>, a type part, a comma and an assembly part, such<br/>
/// as <c>3f0f8f3e-1c2a-4c55-9a51-6d1b8a0e2c11, 0</c>. So it is written whole as the type name, with no assembly name, and Newtonsoft splits it at<br/>
/// that comma when it reads it back.</remarks>
sealed class TypeMapSerializationBinder(ITypeMap typeMap) : ISerializationBinder
{
   internal ITypeMap TypeMap { get; } = typeMap;

   public void BindToName(Type serializedType, out string? assemblyName, out string? typeName)
   {
      assemblyName = null;
      typeName = TypeMap.GetId(serializedType).CanonicalString;
   }

   public Type BindToType(string? assemblyName, string typeName) => TypeMap.GetId(assemblyName == null ? typeName : $"{typeName}, {assemblyName}").Type;
}
