using System.Diagnostics;
using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The storage of a memory image state store that holds its taggregates in memory only: it loads nothing, and a write does nothing.</summary>
sealed class NoStorage : ITaggregateStorage
{
   ///<summary>The one instance: it holds nothing.</summary>
   internal static readonly NoStorage Instance = new();

   NoStorage() {}

   public IReadOnlyList<TaggregateSnapshot> LoadAll() => [];
   public IPreparedWrite Prepare(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete) => EmptyPreparedWrite.Instance;

   ///<summary>Never called because the store rejects a reload when it has no storage.</summary>
   public bool HasSameState(TaggregateSnapshot loaded, object heldSnapshot) => throw new UnreachableException("A memory image state store with no storage is never reloaded.");

   ///<summary>Never called because the store rejects a rewrite when it has no storage.</summary>
   public void WriteAll(IReadOnlyList<TaggregateSnapshot> everything) =>
      throw new UnreachableException("A memory image state store with no storage never writes everything anew.");

   public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
