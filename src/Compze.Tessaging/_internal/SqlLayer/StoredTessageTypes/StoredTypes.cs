using System.Diagnostics.CodeAnalysis;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;

///<summary>The types whose IDs the domain database stores, as the database's type ID interner knows them. A type can be gone: deleted from this<br/>
/// deployment's code since its ID was stored, or no longer mapped. The interner still has the name it last had.</summary>
///<remarks>Made of the interner's functions, since Compze.Tessaging doesn't reference the interner: each Tessaging SQL package registers it.</remarks>
///<param name="tryGetTypeId">Finds the type interned as an ID. Finding none reads every type ID in the database.</param>
///<param name="findLastKnownName">Finds the last known name of the type interned as an ID.</param>
///<param name="getOrInternId">Interns a type, with its name, unless it is interned already.</param>
///<param name="findInternedId">Finds the interned ID of a type by its <see cref="TypeId.CanonicalString"/>.</param>
sealed class StoredTypes(StoredTypes.TryGetTypeId tryGetTypeId, Func<int, string?> findLastKnownName, Func<TypeId, int> getOrInternId, Func<string, int?> findInternedId)
{
   internal delegate bool TryGetTypeId(int internedId, [NotNullWhen(true)] out TypeId? type);

   readonly TryGetTypeId _tryGetTypeId = tryGetTypeId;
   readonly Func<int, string?> _findLastKnownName = findLastKnownName;
   readonly Func<TypeId, int> _getOrInternId = getOrInternId;
   readonly Func<string, int?> _findInternedId = findInternedId;

   ///<summary>Whether this deployment has the type interned as <paramref name="internedId"/>: gives <paramref name="type"/> if so, and<br/>
   /// otherwise <paramref name="gone"/>.</summary>
   internal bool TryResolve(int internedId, [NotNullWhen(true)] out TypeId? type, [NotNullWhen(false)] out GoneType? gone)
   {
      var isFound = _tryGetTypeId(internedId, out type);
      gone = isFound ? null : new GoneType(internedId, _findLastKnownName(internedId) ?? throw new InvalidOperationException($"The domain database stores a tessage of the type interned as {internedId}, and has no record of that type."));
      return isFound;
   }

   ///<summary>The types interned as <paramref name="internedIds"/> that are gone.</summary>
   internal IReadOnlyList<GoneType> FindGone(IEnumerable<int> internedIds)
   {
      var goneTypes = new List<GoneType>();
      foreach(var internedId in internedIds)
         if(!TryResolve(internedId, out _, out var gone)) goneTypes.Add(gone);
      return goneTypes;
   }

   ///<summary>Has the database store the name of <paramref name="type"/>, for <see cref="FindLastKnownName"/> to find once the type is gone.<br/>
   /// For a type that the database stores only as text, inside the body of a tessage.</summary>
   internal void StoreName(TypeId type) => _getOrInternId(type);

   ///<summary>The name last stored of the type whose <see cref="TypeId.CanonicalString"/> is <paramref name="canonicalTypeId"/>, in the form of<br/>
   /// <see cref="GoneType.Name"/>: null when none was.</summary>
   internal string? FindLastKnownName(string canonicalTypeId) =>
      _findInternedId(canonicalTypeId) is {} internedId && _findLastKnownName(internedId) is {} name ? new GoneType(internedId, name).Name : null;
}
