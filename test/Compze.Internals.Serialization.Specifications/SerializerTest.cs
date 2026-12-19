using Compze.TypeIdentifiers;

namespace Compze.Internals.Serialization.Specifications;

///<summary>The base of the specifications of Compze's serializer: a serializer with no rules of its own, for the types this assembly maps.</summary>
public class SerializerTest
{
   ///<summary>The type map of the types this assembly maps, built once for every specification.</summary>
   internal static readonly ITypeMap TypeMap = new TypeMapBuilder().MapTypesFromAssemblyContaining<SerializerTest>().Build();

   internal ICompzeSerializer Serializer { get; } = ICompzeSerializer.For(TypeMap);
}
