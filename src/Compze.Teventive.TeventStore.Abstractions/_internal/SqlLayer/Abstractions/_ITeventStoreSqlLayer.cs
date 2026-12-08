using Compze.Abstractions;
using Compze.Tessaging;

namespace Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;

interface ITeventStoreSqlLayer
{
   void SetupSchemaIfDatabaseUnInitialized();

   IReadOnlyList<TeventDataRow> GetTaggregateHistory(EntityId taggregateId, bool takeWriteLock, int startAfterInsertedVersion = 0);

   ///<summary>As <see cref="GetTaggregateHistory"/> taking the write lock, waiting for the lock, and reading, holding no thread.</summary>
   Task<IReadOnlyList<TeventDataRow>> GetTaggregateHistoryForUpdateAsync(EntityId taggregateId, int startAfterInsertedVersion);
   IEnumerable<TeventDataRow> StreamTevents(int batchSize);
   IReadOnlyList<TaggregateTeventTypeRow> ListTaggregateIdsInCreationOrder();

   ///<summary>The type of each taggregate's last effective tevent, one row a taggregate, in no particular order.</summary>
   IReadOnlyList<TaggregateTeventTypeRow> ListTheLastTeventOfEachTaggregate();
   void InsertSingleTaggregateTevents(IReadOnlyList<TeventDataRow> tevents);
   void UpdateEffectiveVersions(IReadOnlyList<VersionSpecification> versions);

   TeventNeighborhood LoadTeventNeighborHood(TessageId teventId);

   ///<summary>Whether <paramref name="failure"/>, or a failure it wraps, says the database rolled its transaction back as the victim of a<br/>
   /// deadlock, by the database's own error code: the same work, run again in a new transaction, can succeed.</summary>
   bool IsDeadlockVictim(Exception failure);
}
