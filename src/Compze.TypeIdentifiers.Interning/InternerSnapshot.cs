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

   /// <summary>Finds the id of <paramref name="typeId"/> across historical spellings, including a spelling from another
   /// deployment. A shared current name alone cannot establish identity when none of an id's spellings resolve.</summary>
   internal int? FindIdOf(TypeId typeId, ITypeMap typeMap, bool underWriteLock)
   {
      var name = TypeNameNormalization.NameOf(typeId.Type);
      var unresolvedIdsWithTheSameName = Types.Where(it => it.CurrentName == name).Select(it => it.Id).ToHashSet();
      // An unlocked read can observe another writer's identity row before it has inserted the first spelling.
      // Such a mint has not returned an id that any caller could already have used to store data.
      if(!underWriteLock) unresolvedIdsWithTheSameName.IntersectWith(Spellings.Select(it => it.TypeId));
      int? found = null;
      foreach(var (id, resolved, _) in ResolveIds(typeMap))
      {
         unresolvedIdsWithTheSameName.Remove(id);
         if(resolved == typeId && (!found.HasValue || id < found)) found = id;
      }

      if(unresolvedIdsWithTheSameName.Count > 0)
         throw new InvalidOperationException($"'{name}' is already recorded under interned id(s) {string.Join(", ", unresolvedIdsWithTheSameName)}, but none of their stored spellings resolve in this deployment. Restore the type mapping before using this type.");

      return found;
   }

   internal IEnumerable<(int Id, TypeId TypeId, bool HasCurrentSpelling)> ResolveIds(ITypeMap typeMap)
   {
      foreach(var spellingsOfId in Spellings.ToLookup(it => it.TypeId, it => it.TypeString))
      {
         TypeId? resolved = null;
         string? firstSpelling = null;
         foreach(var spelling in spellingsOfId)
         {
            if(!typeMap.TryGetId(spelling, out var next)) continue;
            if(resolved != null && resolved != next)
               throw new InvalidOperationException($"Interned type id {spellingsOfId.Key} has conflicting spellings: '{firstSpelling}' resolves to '{resolved.Type}', and '{spelling}' resolves to '{next.Type}'.");
            resolved = next;
            firstSpelling ??= spelling;
         }

         if(resolved != null)
            yield return (spellingsOfId.Key, resolved, spellingsOfId.Contains(resolved.CanonicalString, StringComparer.Ordinal));
      }
   }
}
