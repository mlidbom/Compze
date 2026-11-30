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

   ///<summary>Every type of the assemblies declared stable-named, whose ids are their .NET names. The framework's types, whose names the<br/>
   /// type map keeps too, aren't among them: no framework type implements or derives from a type of Compze's or of a consumer's.</summary>
   IReadOnlyCollection<Type> TypesOfTheAssembliesDeclaredStableNamed { get; }

   ///<summary>Every generic type definition mapped to a GUID of its own: each of its constructed types gets an id composed of that GUID<br/>
   /// and its type arguments' ids, so these are the types that can't be listed in advance.</summary>
   IReadOnlyCollection<Type> OpenGenericTypesMappedToAGuidOfTheirOwn { get; }

   ///<summary>Whether the type map writes <paramref name="type"/>'s .NET name as it is, as it does for the framework's types and for the<br/>
   /// types of an assembly declared stable, instead of a GUID: such types aren't listed either.</summary>
   bool KeepsTheNameOf(Type type);
}
