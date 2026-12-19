using System.Diagnostics.CodeAnalysis;

namespace Compze.TypeIdentifiers;

/// <summary>
/// Converts between .NET <see cref="Type"/> objects and their canonical <see cref="TypeId"/> identities,
/// and resolves persisted <c>$type</c> strings back to identities. The sole factory for <see cref="TypeId"/>.
/// </summary>
/// <remarks>
/// A map built from an assembly loaded into an <see cref="System.Runtime.Loader.AssemblyLoadContext"/> of its own, such as a plugin's, gives its<br/>
/// types, and arrays and constructed generic types of them, the ids the same types have in the default context, whichever contextual reflection<br/>
/// context is current. A <c>$type</c> string that names a type, rather than giving its GUID, is resolved in the current contextual reflection<br/>
/// context: see <see cref="System.Runtime.Loader.AssemblyLoadContext.EnterContextualReflection()"/>.
/// </remarks>
public interface ITypeMap
{
   /// <summary>Returns the canonical <see cref="TypeId"/> for any type — leaf, constructed, or stable.</summary>
   TypeId GetId(Type type);

   /// <summary>
   /// Resolves a persisted canonical <c>$type</c> string to its canonical <see cref="TypeId"/>. Read
   /// <see cref="TypeId.Type"/> for the resolved .NET type and <see cref="TypeId.CanonicalString"/> for the
   /// persisted form. Throws if the string resolves to a type that is neither mapped nor registered stable.
   /// </summary>
   TypeId GetId(string persistedTypeString);

   /// <summary>
   /// Returns the canonical <see cref="TypeId"/> for <paramref name="type"/>, or <c>false</c> if it is neither
   /// mapped nor resolvable as a stable type — i.e. when <see cref="GetId(Type)"/> would throw.
   /// </summary>
   bool TryGetId(Type type, [NotNullWhen(true)] out TypeId? id);

   /// <summary>
   /// Resolves <paramref name="persistedTypeString"/> as <see cref="GetId(string)"/> does, or returns <c>false</c> where that
   /// would throw because the string names a type this map can't resolve: a GUID it has no mapping for, or a type that
   /// isn't loaded, or is neither mapped nor from a stable assembly. A string that isn't a canonical <c>$type</c> string at
   /// all still throws a <see cref="FormatException"/>.
   /// </summary>
   bool TryGetId(string persistedTypeString, [NotNullWhen(true)] out TypeId? id);

   /// <summary>Throws if any of the given types lack a mapping.</summary>
   void AssertMappingsExistFor(IEnumerable<Type> types);

   ///<summary>Every type an assembly's <see cref="IAssemblyTypeMapper"/> mapped to a GUID of its own, with<br/>
   /// <see cref="IAssemblyTypeMappingRegistrar.Map{T}"/>. With <see cref="TypesOfTheAssembliesDeclaredStableNamed"/>, the types this map<br/>
   /// can list in advance: what a serializer needs that must know beforehand every type a value may have, such as one built on<br/>
   /// System.Text.Json's polymorphism.</summary>
   ///<remarks>An array, or a type constructed from a generic type definition, gets an id composed of its parts' ids when asked, so none<br/>
   /// is listed: see <see cref="OpenGenericTypesMappedToAGuidOfTheirOwn"/>.</remarks>
   IReadOnlyCollection<Type> TypesMappedToAGuidOfTheirOwn { get; }

   ///<summary>Every type of the assemblies declared stable-named, with <see cref="TypeMapBuilder.UseStableNameStrategyForAssemblyContaining{T}"/>,<br/>
   /// whose ids are their .NET names. The framework's types, whose names this map keeps too, aren't among them: see <see cref="KeepsTheNameOf"/>.</summary>
   IReadOnlyCollection<Type> TypesOfTheAssembliesDeclaredStableNamed { get; }

   ///<summary>Every generic type definition an assembly's <see cref="IAssemblyTypeMapper"/> mapped to a GUID of its own, with<br/>
   /// <see cref="IAssemblyTypeMappingRegistrar.MapOpenGeneric"/>. Each type constructed from one gets an id composed of that GUID and its<br/>
   /// type arguments' ids, so these are the types whose values can't be listed in advance.</summary>
   IReadOnlyCollection<Type> OpenGenericTypesMappedToAGuidOfTheirOwn { get; }

   ///<summary>Whether this map writes <paramref name="type"/>'s .NET name as its id, rather than a GUID: as it does for the framework's<br/>
   /// types, and for the types of an assembly declared stable-named.</summary>
   bool KeepsTheNameOf(Type type);
}
