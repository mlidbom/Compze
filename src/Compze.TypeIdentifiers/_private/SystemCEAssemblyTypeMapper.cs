using System.Reflection;
using Compze.SystemCE.CollectionsCE.GenericCE;

namespace Compze.TypeIdentifiers._private;

///<summary>Maps the types of Compze.SystemCE that a consumer may store or send, such as an<br/>
/// <see cref="ImmutableValueEqualityList{T}"/>, so that every <see cref="ITypeMap"/> identifies them with no declaration of the consumer's.<br/>
/// Compze's serializer writes such a value held behind an interface, such as <see cref="IReadOnlyList{T}"/>, with its type identity,<br/>
/// so that it reads back as itself.</summary>
///<remarks>Compze.SystemCE can't declare its own <see cref="IAssemblyTypeMapper"/>, as an assembly does through an<br/>
/// <see cref="AssemblyTypeMapperAttribute"/>: it is released from another repository, Compze.Utilities, and depends on nothing of<br/>
/// Compze's, Compze.TypeIdentifiers, which declares the mapper's interface, included. So<br/>
/// <see cref="TypeMapBuilder"/> maps its types, as declared here, in every builder it makes.</remarks>
sealed class SystemCEAssemblyTypeMapper : IAssemblyTypeMapper
{
   internal static Assembly Assembly => typeof(ImmutableValueEqualityList<>).Assembly;

   public void Map(IAssemblyTypeMappingRegistrar map) => map
     .MapOpenGeneric(typeof(ImmutableValueEqualityList<>), "b98d0d3f-b61f-4371-b5da-9d77d0c439ae");
}
