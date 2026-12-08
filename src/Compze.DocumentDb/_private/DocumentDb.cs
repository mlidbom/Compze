using System.Collections.Concurrent;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using Compze.DocumentDb._internal.SqlLayer;
using Compze.DocumentDb.Exceptions;
using Compze.Abstractions;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Compze.Abstractions.Serialization._internal;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;

namespace Compze.DocumentDb._private;

#pragma warning disable CA1724 // Type name intentionally matches namespace concept
sealed class DocumentDb : IDocumentDb
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Scoped.For<IDocumentDb>()
                                  .CreatedBy((IDocumentDbSqlLayer sqlLayer, ITypeMap typeMap, ITypeIdInterner interner, IDocumentDbSerializer serializer, TimeProvider clock)
                                                => new DocumentDb(serializer, typeMap, interner, sqlLayer, clock)));

   readonly IDocumentDbSerializer _serializer;

   readonly ITypeMap _typeMap;
   readonly ITypeIdInterner _interner;
   readonly ConcurrentDictionary<string, IReadOnlyCollection<int>> _observedIdsByKey = new(StringComparer.Ordinal);
   readonly IDocumentDbSqlLayer _sqlLayer;

   ///<summary>The consumer's clock, which tells the time a document is written at.</summary>
   readonly TimeProvider _clock;

   DocumentDb(IDocumentDbSerializer serializer, ITypeMap typeMap, ITypeIdInterner interner, IDocumentDbSqlLayer sqlLayer, TimeProvider clock)
   {
      _sqlLayer = sqlLayer;
      _clock = clock;
      _serializer = serializer;
      _typeMap = typeMap;
      _interner = interner;
   }

   // A document is identified by (id, concrete type): the same id may hold one document per concrete type. The query
   // therefore filters by the concrete document type, never by the declared TDocument (which may be a base type the
   // caller used at the call site). TDocument is only the type the result is returned as.
   bool IDocumentDb.TryGet<TDocument>(object id, Type documentType, [NotNullWhen(true)] out TDocument? value, Dictionary<Type, Dictionary<string, string>> persistentTDocuments, bool useUpdateLock) where TDocument : class
   {
      value = null;
      var idString = GetIdString(id);

      var type = _typeMap.GetId(documentType);
      var serialized = ReadValueAtKey(idString, type, useUpdateLock);
      if(serialized == null) return false;
      var found = Deserialize<TDocument>(serialized, documentType);

      //Things such as TimeZone etc can cause roundtripping serialization to result in different values from the original so don't cache the read string. Cache the result of serializing it again.
      //performance: Try to find a way to remove the need to do this so that we can get rid of the overhead of an extra serialization.
      persistentTDocuments.GetOrAddDefault(found.GetType())[idString] = _serializer.Serialize(found);

      value = found;
      return true;
   }

   string? ReadValueAtKey(string key, TypeId type, bool useUpdateLock)
   {
      var payloadIds = _interner.LoadedInternedIdsOf(type);
      while(true)
      {
         var rows = _sqlLayer.GetValues(key, new DocumentTypeFilter(type, payloadIds), useUpdateLock);
         _observedIdsByKey[key] = rows.Select(it => it.TypeId).ToArray();
         var matching = rows.Where(it => ResolvesTo(it.TypeId, type)).ToArray();
         if(matching.Length == 0) return null;
         if(matching.Length > 1) throw DocumentTypeFilter.CollidingKeys(type.Type, [key]);
         var match = matching[0];
         if(match.Value != null) return match.Value;

         // Its id was discovered at this key. Request its payload and recheck all ids in that same read.
         if(payloadIds.Contains(match.TypeId))
            throw new InvalidOperationException($"The document with key '{key}' and stored type id {match.TypeId} has no payload.");
         payloadIds = [..payloadIds, match.TypeId];
      }
   }

   public void Add<TDocument>(object id, TDocument value, Dictionary<Type, Dictionary<string, string>> persistentValues) where TDocument : class
   {
      Argument.Assert(value is not null);

      var idString = GetIdString(id);
      var serializedDocument = _serializer.Serialize(value);

      var type = _typeMap.GetId(value.GetType());
      var writingId = _interner.GetOrInternId(type);
      var row = new IDocumentDbSqlLayer.WriteRow(idString, serializedDocument, WriteTime, writingId);
      if(!MutateKey(idString, type, inserting: true, mutation => _sqlLayer.Add(row, mutation)))
         throw new AttemptToSaveAlreadyPersistedValueException(idString, value);

      persistentValues.GetOrAddDefault(value.GetType())[idString] = serializedDocument;
   }

   public static string GetIdString(object id) => id.ToStringNotNull().ToUpperInvariant().TrimEnd(' ');

   public void Remove(object id, Type documentType)
   {
      var key = GetIdString(id);
      if(!MutateKey(key, _typeMap.GetId(documentType), inserting: false, mutation => _sqlLayer.Remove(key, mutation)))
         throw new NoSuchDocumentException(id, documentType);
   }

   public void Update(IEnumerable<KeyValuePair<string, object>> values, Dictionary<Type, Dictionary<string, string>> persistentValues)
   {
      var documents = values.Select(it => (Key: GetIdString(it.Key), Type: _typeMap.GetId(it.Value.GetType()), Serialized: _serializer.Serialize(it.Value))).ToArray();
      foreach(var (key, type, serialized) in documents) UpdateDocument(key, type, serialized, persistentValues);
   }

   void UpdateDocument(string key, TypeId type, string serialized, Dictionary<Type, Dictionary<string, string>> persistentValues)
   {
      var originals = persistentValues.GetOrAddDefault(type.Type);
      if(originals.TryGetValue(key, out var original) && original == serialized) return;

      // A low-level update can arrive without a prior GetForUpdate. Establish that this key has a
      // matching document before asking for a write id, which could mint the survivor's first id.
      if(!_observedIdsByKey.TryGetValue(key, out var seen) || !seen.Any(id => ResolvesTo(id, type)))
      {
         _observedIdsByKey[key] = seen = _sqlLayer.GetStoredIds(key);
         if(CountMatching(key, type, seen) == 0) return;
      }

      var writingId = _interner.GetOrInternId(type);
      var row = new IDocumentDbSqlLayer.WriteRow(key, serialized, WriteTime, writingId);
      if(MutateKey(key, type, inserting: false, mutation => _sqlLayer.Update(row, mutation))) originals[key] = serialized;
   }

   bool MutateKey(string key, TypeId type, bool inserting, Func<DocumentKeyMutation, DocumentKeyMutation.Result> write)
   {
      IReadOnlyCollection<int> seen = _observedIdsByKey.GetValueOrDefault(key) ?? [];
      while(true)
      {
         var result = write(new DocumentKeyMutation(type, _interner, seen));
         _observedIdsByKey[key] = result.StoredIds;
         if(result.Changed) return true;

         var count = CountMatching(key, type, result.StoredIds);
         if(inserting ? count > 0 : count == 0) return false;
         if(seen.ToHashSet().SetEquals(result.StoredIds))
            throw new DBConcurrencyException($"The document with key '{key}' changed while the write was in progress. Retry the operation.");
         seen = result.StoredIds;
      }
   }

   int CountMatching(string key, TypeId type, IReadOnlyCollection<int> ids)
   {
      var count = ids.Count(id => ResolvesTo(id, type));
      if(count > 1) throw DocumentTypeFilter.CollidingKeys(type.Type, [key]);
      return count;
   }

   bool ResolvesTo(int id, TypeId type) => _interner.TryGetTypeId(id, out var resolved) && resolved == type;

   IEnumerable<TDocument> IDocumentDb.GetAll<TDocument>() => ReadAll<TDocument>(filter => _sqlLayer.GetAll(filter));

   public IEnumerable<TDocument> GetAll<TDocument>(IEnumerable<Guid> ids) where TDocument : IEntity =>
      ReadAll<TDocument>(filter => _sqlLayer.GetAll(ids, filter));

   IEnumerable<TDocument> ReadAll<TDocument>(Func<DocumentTypeFilter, IReadOnlyList<IDocumentDbSqlLayer.ReadRow>> read)
   {
      var filter = FilterFor(typeof(TDocument));
      if(filter.IsEmpty) return [];
      var rows = read(filter);
      filter.AssertKeysAreUnique(rows.Select(it => it.Key));
      return rows.Select(it => Deserialize<TDocument>(it.SerializedDocument, typeof(TDocument)));
   }

   public IEnumerable<Guid> GetAllIds<T>() where T : IEntity
   {
      var filter = FilterFor(typeof(T));
      if(filter.IsEmpty) return [];
      var keys = _sqlLayer.GetAllKeys(filter);
      filter.AssertKeysAreUnique(keys);
      return keys.Select(it => Guid.Parse(it.Key)).ToArray();
   }

   DocumentTypeFilter FilterFor(Type type)
   {
      var typeId = _typeMap.GetId(type);
      return new(typeId, _interner.InternedIdsOf(typeId));
   }

   [return: NotNull] TDocument Deserialize<TDocument>(string serialized, Type documentType) =>
      (TDocument)_serializer.Deserialize(documentType, serialized)._assert().NotNull();

   ///<summary>The time a document written now is stored with, by the consumer's clock, in whole microseconds, which every database<br/>
   /// Compze supports stores exactly.</summary>
   DateTime WriteTime => _clock.GetUtcNow().UtcDateTime.TruncateToMicroseconds();
}
