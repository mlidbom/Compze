using System.Collections.Concurrent;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>Records each <see cref="CachedVocabSnapshot"/> the store's serializer reads from its JSON, by its vocab's id, so that a specification<br/>
/// sees which vocabs a load read from their files or rows, and which it took from its load cache.</summary>
///<remarks>Each specification checks only the ids of its own vocabs, which are new for each, so specifications that run at the same<br/>
/// time don't see each other's.</remarks>
static class VocabSnapshotJsonReads
{
   static readonly ConcurrentDictionary<Guid, int> TimesRead = new();

   ///<summary>Called as the serializer has read the snapshot of vocab <paramref name="id"/> from its JSON.</summary>
   internal static void RecordRead(Guid id) => TimesRead.AddOrUpdate(id, 1, (_, times) => times + 1);

   ///<summary>How many times the snapshot of vocab <paramref name="id"/> was read from its JSON since <see cref="ResetReadCount"/>.</summary>
   internal static int GetReadCount(Guid id) => TimesRead.GetValueOrDefault(id);

   internal static void ResetReadCount(Guid id) => TimesRead.TryRemove(id, out _);
}
