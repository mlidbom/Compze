using System.Collections.Concurrent;
using Compze.Abstractions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>Records each <see cref="StoredVocabSnapshot"/> the store's serializer writes, by its vocab's id, so that a specification sees<br/>
/// whose snapshots the store serializes. Told to, it refuses to have one written, as a snapshot that can't be serialized.</summary>
///<remarks>Each specification asks only of the ids of its own vocabs, which are new for each, so specifications that run at the same<br/>
/// time don't see each other's.</remarks>
static class VocabSnapshotSerializations
{
   static readonly ConcurrentDictionary<TaggregateId, int> TimesWritten = new();
   static readonly ConcurrentDictionary<TaggregateId, bool> Refused = new();

   ///<summary>Called as the serializer begins to write the snapshot of vocab <paramref name="id"/>.</summary>
   internal static void Writing(TaggregateId id)
   {
      if(Refused.ContainsKey(id)) throw new InvalidOperationException($"The specification refuses to have taggregate {id} written.");
      TimesWritten.AddOrUpdate(id, 1, (_, times) => times + 1);
   }

   ///<summary>Those of <paramref name="ids"/> whose snapshots were written since <see cref="ForgetWhatWasWrittenOf"/>, in the order given.</summary>
   internal static IReadOnlyList<TaggregateId> WrittenOf(params TaggregateId[] ids) => [..ids.Where(TimesWritten.ContainsKey)];

   internal static void ForgetWhatWasWrittenOf(params TaggregateId[] ids)
   {
      foreach(var id in ids) TimesWritten.TryRemove(id, out _);
   }

   ///<summary>Has every later write of <paramref name="id"/>'s snapshot throw.</summary>
   internal static void RefuseToWrite(TaggregateId id) => Refused[id] = true;
}
