namespace Compze.TypeIdentifiers._internal;

///<summary>An <see cref="ITypeMap"/> that can also list the types it maps to a GUID of their own: each leaf type an assembly's<br/>
/// <see cref="IAssemblyTypeMapper"/> declared. A serializer whose polymorphism needs every derived type of a declared type known in<br/>
/// advance, such as System.Text.Json's, finds them here.</summary>
///<remarks>Constructed generic types, arrays and stable types aren't listed: the type map composes their ids when asked, so there<br/>
/// is no complete list of them.</remarks>
interface ITypeMapListingItsMappedTypes : ITypeMap
{
   ///<summary>Every leaf type mapped to a GUID of its own.</summary>
   IReadOnlyCollection<Type> TypesMappedToAGuidOfTheirOwn { get; }
}
