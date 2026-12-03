using System.Diagnostics.CodeAnalysis;

namespace Compze.TypeIdentifiers.Interning;

/// <summary>
/// Gives a type a durable integer id in one database. Stored rows keep that id when a new spelling is linked
/// to the type, so rows written under an earlier spelling still resolve to its current <see cref="TypeId"/>.
/// <para>The integer belongs to the database that assigned it. Across databases, identify the type by
/// <see cref="TypeId.CanonicalString"/>.</para>
/// </summary>
public interface ITypeIdInterner
{
   /// <summary>Returns the id for writing <paramref name="typeId"/>, assigning and persisting a new one when the type has no id of its own.</summary>
   int GetOrInternId(TypeId typeId);

   /// <summary>Every known stored id that resolves to <paramref name="typeId"/>, including ids of retired types
   /// read as that type. Returns an empty collection when no stored id matches.</summary>
   /// <remarks>A known type is answered from memory. If another deployment subsequently interns a retired
   /// type for the first time, its id joins the collection at the next reload, such as a lookup of an
   /// unknown type or stored id.</remarks>
   IReadOnlyCollection<int> InternedIdsOf(TypeId typeId);

   /// <summary>Returns the ids already loaded for <paramref name="typeId"/> without querying storage, even before first use.
   /// The collection can be incomplete or empty for a stored type. Resolve the ids you find in rows with
   /// <see cref="TryGetTypeId"/> to discover whether those rows also hold the requested type.</summary>
   IReadOnlyCollection<int> LoadedInternedIdsOf(TypeId typeId);

   /// <summary>Resolves an interned id back to its canonical <see cref="TypeId"/>.</summary>
   TypeId GetTypeId(int internedId);

   /// <summary>Resolves an interned id when one of its stored spellings maps to a type in this deployment.
   /// Returns false for an unknown id or when none of its spellings resolve.</summary>
   bool TryGetTypeId(int internedId, [NotNullWhen(true)] out TypeId? typeId);
}
