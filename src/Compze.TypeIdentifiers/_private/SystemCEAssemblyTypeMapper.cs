using System.Reflection;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;

namespace Compze.TypeIdentifiers._private;

///<summary>Maps the types of Compze.Internals.SystemCE that a consumer may store or send, such as an <see cref="ImmutableValueEqualityList{T}"/><br/>
/// behind an <see cref="IReadOnlyList{T}"/>, so that every <see cref="ITypeMap"/> identifies them with no declaration of the consumer's.</summary>
///<remarks>Compze.Internals.SystemCE can't declare its own <see cref="IAssemblyTypeMapper"/>, as an assembly does through an<br/>
/// <see cref="AssemblyTypeMapperAttribute"/>: Compze.TypeIdentifiers, which declares the mapper's interface, is built on it. So<br/>
/// <see cref="TypeMapBuilder"/> maps its types, as declared here, in every builder it makes.</remarks>
sealed class SystemCEAssemblyTypeMapper : IAssemblyTypeMapper
{
   internal static Assembly Assembly => typeof(ImmutableValueEqualityList<>).Assembly;

   public void Map(IAssemblyTypeMappingRegistrar map) => map
     .MapOpenGeneric(typeof(ImmutableValueEqualityList<>), "b98d0d3f-b61f-4371-b5da-9d77d0c439ae");
}
