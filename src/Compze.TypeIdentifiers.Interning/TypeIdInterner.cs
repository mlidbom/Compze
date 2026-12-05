using System.Diagnostics.CodeAnalysis;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using Compze.TypeIdentifiers.Interning._private;

namespace Compze.TypeIdentifiers.Interning;

/// <summary>
/// Engine-agnostic <see cref="ITypeIdInterner"/>: an in-memory model over the per-database type-identity
/// tables, loaded once on first use. A conceptual type owns one database-local <c>int</c> (<see cref="TypeId"/>
/// is the public currency; the canonical string is its spelling), and every spelling the type has ever been
/// persisted as resolves back to that one id — so a row written under any past spelling resolves through the id
/// to the type's current form. New spellings and renames are linked durably by a reconciliation pass at load
/// time; minting a never-before-seen type and that reconciliation both run under the persistence's cross-process
/// write lock.
/// </summary>
public sealed class TypeIdInterner : ITypeIdInterner
{
   readonly ITypeIdInternerPersistence _persistence;
   readonly ITypeMap _typeMap;

   // Thread-safe maps. The persistence serialises writers (its cross-process write lock, or — on SQLite — its
   // single-writer gate), so the model is mutated without any additional in-process lock here: every update is
   // either an idempotent merge or a thread-safe dictionary write.
   readonly ConcurrentDictionary<int, Type> _idToType = new();
   readonly ConcurrentDictionary<Type, ImmutableHashSet<int>> _readIdsByType = new();
   // A type can already be read by an old spelling while its current spelling still needs to be linked durably.
   readonly ConcurrentDictionary<Type, int> _idsWithCurrentSpelling = new();
   readonly ConcurrentDictionary<int, string> _currentNameById = new();
   volatile bool _loaded;

   /// <summary>Creates an interner backed by <paramref name="persistence"/>, using <paramref name="typeMap"/> to resolve persisted spellings to .NET types.</summary>
   TypeIdInterner(ITypeIdInternerPersistence persistence, ITypeMap typeMap)
   {
      _persistence = persistence;
      _typeMap = typeMap;
   }

   /// <summary>Creates an <see cref="ITypeIdInterner"/> backed by <paramref name="persistence"/> and <paramref name="typeMap"/>.</summary>
   public static ITypeIdInterner For(ITypeIdInternerPersistence persistence, ITypeMap typeMap) => new TypeIdInterner(persistence, typeMap);

   /// <inheritdoc />
   public int GetOrInternId(TypeId typeId)
   {
      EnsureLoaded();
      if(_idsWithCurrentSpelling.TryGetValue(typeId.Type, out var existing))
         return existing;

      typeId = _typeMap.GetId(typeId.Type);
      // Not in the cache. Another process may already have interned it since we loaded — so probe the database
      // before minting.
      return TryResolveExistingId(typeId, out var found) ? found : InternUnderWriteLock(typeId);
   }

   /// <inheritdoc />
   public IReadOnlyCollection<int> InternedIdsOf(TypeId typeId)
   {
      EnsureLoaded();
      if(_readIdsByType.TryGetValue(typeId.Type, out var ids)) return ids;
      MergeSnapshot(_persistence.LoadAll(), reconcile: false, requestedType: _typeMap.GetId(typeId.Type));
      return LoadedInternedIdsOf(typeId);
   }

   /// <inheritdoc />
   public IReadOnlyCollection<int> LoadedInternedIdsOf(TypeId typeId)
   {
      //review-naming: LoadedInternedIdsOf is the memory-only lookup of a possibly incomplete set of stored ids.
      return _readIdsByType.TryGetValue(typeId.Type, out var ids) ? ids : ImmutableHashSet<int>.Empty;
   }

   bool TryResolveExistingId(TypeId typeId, out int internedId)
   {
      if(_persistence.FindIdBySpelling(typeId.CanonicalString) is {} id)
      {
         CacheResolved(typeId.Type, id);
         internedId = id;
         return true;
      }

      internedId = 0;
      return false;
   }

   // Records an id<->type resolution discovered from the database. Both directions are safe to cache: every
   // engine commits a mint independently of the business transaction, durable the moment it is written, so a
   // resolved id and its type are never undone under the cache.
   void CacheResolved(Type type, int id)
   {
      CacheReadable(type, ImmutableHashSet.Create(id));
      _idsWithCurrentSpelling[type] = id;
   }

   void CacheReadable(Type type, ImmutableHashSet<int> ids)
   {
      _readIdsByType.AddOrUpdate(type, static (_, added) => added, static (_, known, added) => known.Union(added), ids);
      foreach(var id in ids) _idToType[id] = type;
   }

   /// <inheritdoc />
   public TypeId GetTypeId(int internedId) =>
      TryGetTypeId(internedId, out var typeId) ? typeId : throw UnresolvableId(internedId);

   /// <inheritdoc />
   public bool TryGetTypeId(int internedId, [NotNullWhen(true)] out TypeId? typeId)
   {
      EnsureLoaded();
      if(!_idToType.TryGetValue(internedId, out var type))
      {
         //Another process may have interned the type or linked a spelling this deployment knows since our last load.
         //performance: Repeated misses rescan all spellings, including for previously unresolvable IDs. Batch resolution
         //   could refresh once per set while still learning spellings linked by another process.
         MergeSnapshot(_persistence.LoadAll(), reconcile: false);
         if(!_idToType.TryGetValue(internedId, out type))
         {
            typeId = null;
            return false;
         }
      }

      typeId = _typeMap.GetId(type);
      return true;
   }

   int InternUnderWriteLock(TypeId typeId)
   {
      var id = _persistence.MutateUnderWriteLock(session => new InternedTypeWriter(session, _typeMap).GetOrInternId(typeId));
      _currentNameById[id] = TypeNameNormalization.NameOf(typeId.Type);
      CacheResolved(typeId.Type, id);
      return id;
   }

   void EnsureLoaded()
   {
      if(_loaded)
         return;

      // No in-process lock: every caller that arrives before the first load has finished loads too. Every step is idempotent (and the
      // persistence serialises the reconciliation writes), so the redundant loads are harmless to correctness.
      //performance: at a database's first use under many units of work at once, each of them loads, through the interner's pool of
      //   two connections, while the others wait for those connections: up to 128 loads in
      //   The_tevent_store_that_more_units_of_work_than_its_connection_pool_holds_add_users_to_at_once. One load that the others wait
      //   for would do, provided a failed load doesn't fail every later caller for good, as RunOnce's first call does.
      _persistence.EnsureInitialized();
      MergeSnapshot(_persistence.LoadAll(), reconcile: true);
      _loaded = true;
   }

   void MergeSnapshot(InternerSnapshot snapshot, bool reconcile, TypeId? requestedType = null)
   {
      // Resolve before publishing any entry: every resolvable spelling of one id must agree on its type.
      var resolved = snapshot.ResolveIds(_typeMap).ToLookup(it => it.TypeId);
      if(requestedType != null) snapshot.AssertNoUnresolvedIdentityWithSameName(requestedType, resolved.SelectMany(it => it), underWriteLock: false);
      var work = new List<(int Id, TypeId? SpellingToAdd, string? NameToRecord)>();
      foreach(var (id, currentName) in snapshot.Types)
         _currentNameById[id] = currentName;

      foreach(var idsOfType in resolved)
      {
         var current = idsOfType.Key;
         CacheReadable(current.Type, idsOfType.Select(it => it.Id).ToImmutableHashSet());

         var owner = InternerSnapshot.ResolvedIdentity.ForWriting(idsOfType);
         if(owner == null) continue;
         var id = owner.Id;
         var hasCurrentSpelling = owner.HasCurrentSpelling;
         if(hasCurrentSpelling) _idsWithCurrentSpelling[current.Type] = id;

         if(!reconcile) continue;
         var name = TypeNameNormalization.NameOf(current.Type);
         var nameChanged = !_currentNameById.TryGetValue(id, out var storedName) || storedName != name;
         if(!hasCurrentSpelling || nameChanged)
            work.Add((id, hasCurrentSpelling ? null : current, nameChanged ? name : null));
      }

      if(work.Count > 0) Reconcile(work);
   }

   void Reconcile(List<(int Id, TypeId? SpellingToAdd, string? NameToRecord)> work)
   {
      var linked = _persistence.MutateUnderWriteLock(session =>
      {
         var writer = new InternedTypeWriter(session, _typeMap);
         var links = new List<(Type Type, int Id)>();
         foreach(var (id, spellingToAdd, nameToRecord) in work)
         {
            if(spellingToAdd != null)
            {
               var linkedId = writer.FindOrLinkCurrentSpelling(spellingToAdd)
                              ?? throw new InvalidOperationException($"Stored spellings of interned id {id} no longer resolve to '{spellingToAdd}'.");
               links.Add((spellingToAdd.Type, linkedId));
            }

            if(nameToRecord != null) writer.RecordNameIfChanged(id, nameToRecord);
         }

         return links;
      });
      foreach(var (type, id) in linked) CacheResolved(type, id);
      foreach(var (id, _, name) in work)
         if(name != null) _currentNameById[id] = name;
   }

   InvalidOperationException UnresolvableId(int internedId) =>
      _currentNameById.TryGetValue(internedId, out var lastKnownName)
         ? new InvalidOperationException(
            $"Interned type id {internedId}, last known as '{lastKnownName}', no longer resolves to a .NET type. If a type was renamed, the mapping change must be deployed and started once before the rename so its old and new names are linked; renaming in the same step strands the data written under the old name.")
         : new InvalidOperationException($"No interned type is recorded for id {internedId}.");
}
