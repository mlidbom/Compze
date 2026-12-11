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
}
