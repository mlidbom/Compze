using Compze.Abstractions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.TeventStore.Abstractions._internal;
using Compze.Teventive.TeventStore._internal;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.TypeIdentifiers;
using JetBrains.Annotations;
using static Compze.Contracts.Contract;
using Compze.Teventive.TeventStore.Refactoring.Migrations._private;
using Compze.Teventive.Taggregates.Tevents._internal;

namespace Compze.Teventive.TeventStore._private;

[UsedImplicitly] partial class TeventStore : ITeventStore
{
   readonly ITypeMap _typeMap;
   readonly TeventStoreSerializer _serializer;
   static readonly ILogger Log = CompzeLogger.For<TeventStore>();

   readonly ITeventStoreSqlLayer _sqlLayer;

   readonly TeventCache _cache;
   readonly Func<IReadOnlyList<ITeventMigration>> _migrations;

   ///<summary>A singleton: the store keeps no state of its own, and a store's reader, which is a singleton, needs it. Registered as<br/>
   /// itself too, for the taggregate store that keeps taggregates in it, which asks it what only this class answers.</summary>
   internal static void RegisterWith(IComponentRegistrar registrar, Func<IReadOnlyList<ITeventMigration>> migrations)
      => registrar.Register(Singleton.For<ITeventStore, TeventStore>()
                                     .CreatedBy((ITeventStoreSqlLayer sqlLayer, ITypeMap typeMap, TeventStoreSerializer serializer, TeventCache cache) =>
                                                   new TeventStore(sqlLayer, typeMap, serializer, cache, migrations)));

   ///<summary><paramref name="migrations"/> is called at each use, so that the migrations may change while the store lives, as<br/>
   /// the migration specifications change them.</summary>
   TeventStore(ITeventStoreSqlLayer sqlLayer, ITypeMap typeMap, TeventStoreSerializer serializer, TeventCache cache, Func<IReadOnlyList<ITeventMigration>> migrations)
   {
      _typeMap = typeMap;
      _serializer = serializer;
      Log.Debug("Constructor called");

      _migrations = migrations;

      _cache = cache;
      _sqlLayer = sqlLayer;
   }

   public IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> GetTaggregateHistoryForUpdate(EntityId id) => GetTaggregateHistoryForUpdate(id, CancellationToken.None);

   ///<summary>As <see cref="GetTaggregateHistoryForUpdate(EntityId)"/>: <paramref name="cancellationToken"/> ends the wait for the<br/>
   /// taggregate's lock in the database, with an <see cref="OperationCanceledException"/>.</summary>
   internal IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> GetTaggregateHistoryForUpdate(EntityId id, CancellationToken cancellationToken) =>
      ReadTheHistoryForUpdateOf(id, cancellationToken).WrappedTevents;

   public IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> GetTaggregateHistory(EntityId id) => ReadTheHistoryOf(id).WrappedTevents;

   ///<summary>As <see cref="GetTaggregateHistoryForUpdate(EntityId,CancellationToken)"/>, waiting for the taggregate's lock in the database,<br/>
   /// and reading, holding no thread.</summary>
   internal async Task<IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>>> GetTaggregateHistoryForUpdateAsync(EntityId id, TaggregateStoreCalls calls, CancellationToken cancellationToken)
   {
      _sqlLayer.SetupSchemaIfDatabaseUnInitialized();
      while(true)
      {
         var cachedTaggregateHistory = _cache.Get(id);
         var rows = await _sqlLayer.GetTaggregateHistoryForUpdateAsync(id, cachedTaggregateHistory.MaxSeenInsertedVersion, cancellationToken).caf();
         if(calls.InSynchronousCallback(() => TheHistoryOf(id, cachedTaggregateHistory, HydrateTevents(rows))) is {} history) return history.WrappedTevents;
      }
   }

   ///<summary>The history of the taggregate <paramref name="taggregateId"/>, read from the database with the database's lock on the<br/>
   /// taggregate, which <paramref name="cancellationToken"/> ends the wait for.</summary>
   TeventCache.Entry ReadTheHistoryForUpdateOf(EntityId taggregateId, CancellationToken cancellationToken) =>
      ReadTheHistoryOf(taggregateId, insertedAfter => _sqlLayer.GetTaggregateHistoryForUpdate(taggregateId, insertedAfter, cancellationToken));

   ///<summary>The history of the taggregate <paramref name="taggregateId"/>, read from the database without its lock.</summary>
   TeventCache.Entry ReadTheHistoryOf(EntityId taggregateId) =>
      ReadTheHistoryOf(taggregateId, insertedAfter => _sqlLayer.GetTaggregateHistory(taggregateId, insertedAfter));

   ///<summary>The history of the taggregate <paramref name="taggregateId"/>: what the cache holds of it, and the rows<br/>
   /// <paramref name="readTheRowsInsertedAfter"/> reads from the database after the last inserted version the cache has seen.</summary>
   TeventCache.Entry ReadTheHistoryOf(EntityId taggregateId, Func<int, IReadOnlyList<TeventDataRow>> readTheRowsInsertedAfter)
   {
      _sqlLayer.SetupSchemaIfDatabaseUnInitialized();
      while(true)
      {
         var cachedTaggregateHistory = _cache.Get(taggregateId);
         var newHistoryFromSqlLayer = HydrateTevents(readTheRowsInsertedAfter(cachedTaggregateHistory.MaxSeenInsertedVersion));
         if(TheHistoryOf(taggregateId, cachedTaggregateHistory, newHistoryFromSqlLayer) is {} history) return history;
      }
   }

   ///<summary>The history of the taggregate <paramref name="taggregateId"/>: what the cache held, <paramref name="cachedTaggregateHistory"/>,<br/>
   /// and what the SQL layer has newer, <paramref name="newHistoryFromSqlLayer"/>, migrated and cached. Null when migrations were persisted<br/>
   /// while the cache held the history: the cache no longer holds it, and the whole history is to be read again.</summary>
   TeventCache.Entry? TheHistoryOf(EntityId taggregateId, TeventCache.Entry cachedTaggregateHistory, TaggregateTeventWithRefactoringInformation[] newHistoryFromSqlLayer)
   {
      if(newHistoryFromSqlLayer.Length == 0)
      {
         return cachedTaggregateHistory;
      }

      var newerMigratedTeventsExist = newHistoryFromSqlLayer.Where(IsRefactoringTevent).Any();

      var cachedMigratedHistoryExists = cachedTaggregateHistory.MaxSeenInsertedVersion > 0;

      var migrationsHaveBeenPersistedWhileWeHeldTeventsInCache = cachedMigratedHistoryExists && newerMigratedTeventsExist;
      if(migrationsHaveBeenPersistedWhileWeHeldTeventsInCache)
      {
         _cache.Remove(taggregateId);
         return null;
      }

      var newTeventsFromSqlLayer = newHistoryFromSqlLayer.Select(it => it.WrappedTevent).ToArray();
      if(cachedTaggregateHistory.WrappedTevents.Count == 0)
      {
         TaggregateHistoryValidator.ValidateHistory(taggregateId, newTeventsFromSqlLayer);
      }

      var newTaggregateHistory = cachedTaggregateHistory.WrappedTevents.Count == 0
                                   ? SingleTaggregateInstanceTeventStreamMutator.MutateCompleteTaggregateHistory(_migrations(), newTeventsFromSqlLayer)
                                   : [.. cachedTaggregateHistory.WrappedTevents, .. newTeventsFromSqlLayer];

      if(cachedMigratedHistoryExists)
      {
         SingleTaggregateInstanceTeventStreamMutator.AssertMigrationsAreIdempotent(_migrations(), newTaggregateHistory);
      }

      var maxSeenInsertedVersion = newHistoryFromSqlLayer.Max(tevent => tevent.StorageInformation.InsertedVersion);
      TaggregateHistoryValidator.ValidateHistory(taggregateId, newTaggregateHistory);
      var history = new TeventCache.Entry(wrappedTevents: newTaggregateHistory, maxSeenInsertedVersion: maxSeenInsertedVersion);
      _cache.Store(taggregateId, history);
      return history;
   }

   ITaggregateTevent<ITaggregateTeventWithIdentity> HydrateTevent(TeventDataRow teventDataRowRow)
   {
      var wrappedTevent = _serializer.Deserialize(wrapperTeventType: teventDataRowRow.TeventType.Type, json: teventDataRowRow.TeventJson);
      ((IMutableTaggregateTevent)wrappedTevent.Tevent).SetTaggregateIdInternal(teventDataRowRow.TaggregateId);
      ((IMutableTaggregateTevent)wrappedTevent.Tevent).SetTaggregateVersionInternal(teventDataRowRow.TaggregateVersion);
      ((IMutableTaggregateTeventWithIdentity)wrappedTevent.Tevent).SetTessageIdInternal(teventDataRowRow.TeventId);
      ((IMutableTaggregateTevent)wrappedTevent.Tevent).SetUtcTimeStampInternal(new DateTimeOffset(teventDataRowRow.UtcTimeStamp.Ticks, TimeSpan.Zero));
      return wrappedTevent;
   }

   TaggregateTeventWithRefactoringInformation[] HydrateTevents(IEnumerable<TeventDataRow> rows) =>
      [..rows.Select(it => new TaggregateTeventWithRefactoringInformation(HydrateTevent(it), it.StorageInformation))];

   static bool IsRefactoringTevent(TaggregateTeventWithRefactoringInformation tevent) => tevent.StorageInformation.RefactoringInformation != null;

   IEnumerable<ITaggregateTevent<ITaggregateTeventWithIdentity>> StreamTevents(int batchSize)
   {
      var streamMutator = CompleteTeventStoreStreamMutator.Create(_migrations());
      return streamMutator.Mutate(_sqlLayer.StreamTevents(batchSize).Select(HydrateTevent));
   }

   public void StreamTevents(int batchSize, Action<IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>>> handleTevents)
   {
      _sqlLayer.SetupSchemaIfDatabaseUnInitialized();

      var batches = StreamTevents(batchSize)
                   .ChopIntoSizesOf(batchSize)
                   .Select(batch => batch.ToList());
      foreach(var batch in batches)
      {
         handleTevents(batch);
      }
   }

   public void SaveSingleTaggregateTevents(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> wrappedTevents)
   {
      _sqlLayer.SetupSchemaIfDatabaseUnInitialized();

      var taggregateId = wrappedTevents[0].Tevent.TaggregateId;

      if(wrappedTevents.Any(it => it.Tevent.TaggregateId != taggregateId))
      {
         throw new ArgumentException("Got tevents from multiple Taggregates. This is not supported.");
      }

      var historyTheyFollow = TheHistoryTheTeventsFollow(taggregateId, wrappedTevents[0]);
      var specifications = wrappedTevents.Select(historyTheyFollow.CreateInsertionSpecificationForNewTevent).ToArray();

      var teventRows = wrappedTevents
                     .Select(wrappedTevent => new TeventDataRow(specification: historyTheyFollow.CreateInsertionSpecificationForNewTevent(wrappedTevent), _typeMap.GetId(wrappedTevent.GetType()), teventAsJson: _serializer.Serialize(wrappedTevent)))
                     .ToList();

      teventRows.ForEach(it => it.StorageInformation.EffectiveVersion = it.TaggregateVersion);
      _sqlLayer.InsertSingleTaggregateTevents(teventRows);

      var completeTaggregateHistory = historyTheyFollow
                                    .WrappedTevents.Concat(wrappedTevents)
                                    .ToArray();
      SingleTaggregateInstanceTeventStreamMutator.AssertMigrationsAreIdempotent(_migrations(), completeTaggregateHistory);
      TaggregateHistoryValidator.ValidateHistory(taggregateId, completeTaggregateHistory);

      _cache.Store(taggregateId,
                   new TeventCache.Entry(completeTaggregateHistory,
                                        maxSeenInsertedVersion: specifications.Max(specification => specification.InsertedVersion)));
   }

   ///<summary>The history of the taggregate <paramref name="taggregateId"/> that tevents beginning with <paramref name="firstTevent"/> are<br/>
   /// appended to: the one the ambient transaction read. When the transaction hasn't read the taggregate, and the tevents continue a history<br/>
   /// rather than begin one, it's read now, with the database's lock on the taggregate: what the shared cache holds may be older, or nothing.</summary>
   TeventCache.Entry TheHistoryTheTeventsFollow(EntityId taggregateId, ITaggregateTevent<ITaggregateTeventWithIdentity> firstTevent) =>
      firstTevent.Tevent.TaggregateVersion > 1 && !_cache.TheTransactionHasAHistoryOf(taggregateId)
         ? ReadTheHistoryForUpdateOf(taggregateId, CancellationToken.None)
         : _cache.Get(taggregateId);

   public IEnumerable<EntityId> StreamTaggregateIdsInCreationOrder(Type? teventType = null)
   {
      Argument.Assert(teventType == null || teventType.IsInterface && (typeof(ITaggregateTeventWithIdentity).IsAssignableFrom(teventType) || typeof(IPublisherTevent<ITaggregateTeventWithIdentity>).IsAssignableFrom(teventType)));

      _sqlLayer.SetupSchemaIfDatabaseUnInitialized();
      //The rows store wrapper types, so an inner tevent type filter is translated: it matches every wrapping of that tevent type.
      var wrapperTypeToMatch = teventType == null ? null : PublisherTevent.WrapperTypeMatchingAllWrappingsOf(teventType);
      return _sqlLayer.ListTaggregateIdsInCreationOrder()
                              .Where(it => wrapperTypeToMatch == null || wrapperTypeToMatch.IsAssignableFrom(it.TypeId.Type))
                              .Select(it => it.TaggregateId);
   }

   ///<summary>The ids of the deleted taggregates: those whose history ends with an <see cref="ITaggregateDeletedTevent"/>. The store keeps<br/>
   /// their histories. Read through the ambient transaction, so it includes a deletion the transaction has written.</summary>
   ///<remarks>One row a taggregate is read, the type of its last effective tevent: a scan, as <see cref="StreamTaggregateIdsInCreationOrder"/> is.</remarks>
   internal IReadOnlySet<EntityId> IdsOfDeletedTaggregates()
   {
      _sqlLayer.SetupSchemaIfDatabaseUnInitialized();
      var deletingTevents = PublisherTevent.WrapperTypeMatchingAllWrappingsOf(typeof(ITaggregateDeletedTevent));
      return _sqlLayer.ListTheLastTeventOfEachTaggregate()
                      .Where(it => deletingTevents.IsAssignableFrom(it.TypeId.Type))
                      .Select(it => it.TaggregateId)
                      .ToHashSet();
   }

   internal class TaggregateTeventWithRefactoringInformation(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent, TaggregateTeventStorageInformation storageInformation)
   {
      internal ITaggregateTevent<ITaggregateTeventWithIdentity> WrappedTevent { get; } = wrappedTevent;
      internal TaggregateTeventStorageInformation StorageInformation { get; } = storageInformation;
   }

   public void Dispose() {}
}
