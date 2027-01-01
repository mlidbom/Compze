using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A vocab whose snapshot is a string, its id, which is serialized as a JSON string, not as an object.</summary>
class VocabWithTextSnapshot(TaggregateDependencies dependencies) : StoredVocab(dependencies), ISnapshotable<VocabWithTextSnapshot, string>
{
   static readonly TeventRouting<VocabWithTextSnapshot, IStoredVocabTevent> VocabWithTextSnapshotAppliers = Appliers.Extend<VocabWithTextSnapshot>(_ => {});

   protected override TeventRouting TeventAppliers => VocabWithTextSnapshotAppliers;

   string ISnapshotable<VocabWithTextSnapshot, string>.TakeSnapshot() => Id.Value.ToString();

   public void RestoreFrom(string snapshot) => RestoreIdentity(new EntityId(Guid.Parse(snapshot)));
}