using Compze.TypeIdentifiers._internal;
using Compze.TypeIdentifiers.Interning._private;

namespace Compze.TypeIdentifiers.Interning;

/// <summary>
/// A point-in-time read of the type-identity tables, used to warm the interner's in-memory model: the
/// conceptual ids with their current names, and every spelling mapped to its id.
/// </summary>
public sealed class InternerSnapshot(
   IReadOnlyList<(int Id, string CurrentName)> types,
   IReadOnlyList<(int TypeId, string TypeString)> spellings)
{
   /// <summary>The conceptual type ids paired with their current fully-qualified names.</summary>
   internal IReadOnlyList<(int Id, string CurrentName)> Types { get; } = types;
   /// <summary>Every persisted <c>$type</c> spelling paired with the conceptual id it resolves to.</summary>
   internal IReadOnlyList<(int TypeId, string TypeString)> Spellings { get; } = spellings;

   /// <summary>Finds all identities read as <paramref name="typeId"/> across historical spellings, including a spelling from another
   /// deployment. A shared current name alone cannot establish identity when none of an id's spellings resolve.</summary>
   internal IReadOnlyList<ResolvedIdentity> IdentitiesOf(TypeId typeId, ITypeMap typeMap, bool underWriteLock)
   {
      var resolved = ResolveIds(typeMap).ToArray();
      AssertNoUnresolvedIdentityWithSameName(typeId, resolved, underWriteLock);
      return resolved.Where(it => it.TypeId == typeId).ToArray();
   }

   internal void AssertNoUnresolvedIdentityWithSameName(TypeId typeId, IEnumerable<ResolvedIdentity> resolved, bool underWriteLock)
   {
      var name = TypeNameNormalization.NameOf(typeId.Type);
      var unresolved = Types.Where(it => it.CurrentName == name).Select(it => it.Id).ToHashSet();
      // An unlocked read can see an identity before its first spelling. Its writer has yet to return that id.
      if(!underWriteLock) unresolved.IntersectWith(Spellings.Select(it => it.TypeId));
      unresolved.ExceptWith(resolved.Select(it => it.Id));
      if(unresolved.Count > 0)
         throw new InvalidOperationException($"'{name}' is already recorded under interned id(s) {string.Join(", ", unresolved)}, but none of their stored spellings resolve in this deployment. Restore the type mapping before using this type.");
   }

   internal sealed class ResolvedIdentity(int id, TypeId typeId, bool hasCurrentSpelling, bool readsRetiredType)
   {
      internal int Id { get; } = id;
      internal TypeId TypeId { get; } = typeId;
      internal bool HasCurrentSpelling { get; } = hasCurrentSpelling;
      bool ReadsRetiredType { get; } = readsRetiredType;

      internal static ResolvedIdentity? ForWriting(IEnumerable<ResolvedIdentity> identities)
      {
         ResolvedIdentity? oldest = null;
         foreach(var identity in identities)
         {
            if(identity.HasCurrentSpelling) return identity;
            if(!identity.ReadsRetiredType && (oldest == null || identity.Id < oldest.Id)) oldest = identity;
         }

         return oldest;
      }
   }

   internal IEnumerable<ResolvedIdentity> ResolveIds(ITypeMap typeMap)
   {
      foreach(var spellingsOfId in Spellings.ToLookup(it => it.TypeId, it => it.TypeString))
      {
         TypeId? resolved = null;
         string? firstSpelling = null;
         var readsRetiredType = false;
         foreach(var spelling in spellingsOfId)
         {
            if(!typeMap.TryGetId(spelling, out var next)) continue;
            if(resolved != null && resolved != next)
               throw new InvalidOperationException($"Interned type id {spellingsOfId.Key} has conflicting spellings: '{firstSpelling}' resolves to '{resolved.Type}', and '{spelling}' resolves to '{next.Type}'.");
            if(spelling != next.CanonicalString && PersistedTypeSpelling.UsesRetiredTypeMapping(typeMap, spelling)) readsRetiredType = true;
            resolved = next;
            firstSpelling ??= spelling;
         }

         if(resolved != null)
            yield return new(spellingsOfId.Key, resolved, spellingsOfId.Contains(resolved.CanonicalString, StringComparer.Ordinal), readsRetiredType);
      }
   }
}
