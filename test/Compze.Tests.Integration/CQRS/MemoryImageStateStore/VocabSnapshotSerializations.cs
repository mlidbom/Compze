using System.Collections.Concurrent;
using Compze.Abstractions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>Records each <see cref="StoredVocabSnapshot"/> the store's serializer writes, by its vocab's id, so that a specification sees<br/>
/// whose snapshots the store serializes. It can reject a write to simulate a serialization failure.</summary>
///<remarks>Each specification checks only the ids of its own vocabs, which are new for each, so specifications that run at the same<br/>
/// time don't see each other's.</remarks>
static class VocabSnapshotSerializations
{
   static readonly ConcurrentDictionary<EntityId, int> TimesWritten = new();
   static readonly ConcurrentDictionary<EntityId, bool> RejectedIds = new();

   ///<summary>Called as the serializer starts to write the snapshot of vocab <paramref name="id"/>.</summary>
   internal static void RecordWrite(EntityId id)
   {
      if(RejectedIds.ContainsKey(id)) throw new InvalidOperationException($"The specification rejects serialization of taggregate {id}.");
      TimesWritten.AddOrUpdate(id, 1, (_, times) => times + 1);
   }

   ///<summary>Those of <paramref name="ids"/> whose snapshots were written since <see cref="ResetWriteCounts"/>, in the order given.</summary>
   internal static IReadOnlyList<EntityId> GetWrittenIds(params EntityId[] ids) => [..ids.Where(TimesWritten.ContainsKey)];

   internal static void ResetWriteCounts(params EntityId[] ids)
   {
      foreach(var id in ids) TimesWritten.TryRemove(id, out _);
   }

   ///<summary>Has every later write of <paramref name="id"/>'s snapshot throw.</summary>
   internal static void RejectWrites(EntityId id) => RejectedIds[id] = true;
}
