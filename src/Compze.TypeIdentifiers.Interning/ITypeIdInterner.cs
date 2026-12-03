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
   /// <summary>Returns the interned id for <paramref name="typeId"/>, assigning and persisting a new one if it has never been seen.</summary>
   int GetOrInternId(TypeId typeId);

   /// <summary>
   /// Returns the interned id for <paramref name="typeId"/> if it has already been interned, otherwise <c>false</c>.
   /// A type that was never interned cannot be referenced by any stored row, so callers treat a <c>false</c>
   /// result as "nothing stored can match this type".
   /// </summary>
   bool TryGetInternedId(TypeId typeId, out int internedId);

   /// <summary>Resolves an interned id back to its canonical <see cref="TypeId"/>.</summary>
   TypeId GetTypeId(int internedId);

   /// <summary>Resolves an interned id when one of its stored spellings maps to a type in this deployment.
   /// Returns false for an unknown id or when none of its spellings resolve.</summary>
   bool TryGetTypeId(int internedId, [NotNullWhen(true)] out TypeId? typeId);
}
