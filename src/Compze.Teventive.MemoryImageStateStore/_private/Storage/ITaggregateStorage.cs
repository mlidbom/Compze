using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>Where a memory image state store persists its committed taggregates of some or all of its classes, such as a file for each taggregate.<br/>
/// Narrow: it knows snapshots of the taggregates' state, which it may write in any form it likes, not taggregates.</summary>
///<remarks>A write has two steps, because a transaction has two. The store calls <see cref="Prepare"/> when the unit of work's<br/>
/// transaction prepares, once its tevents are dispatched, and <see cref="IPreparedWrite.Commit"/> or<br/>
/// <see cref="IPreparedWrite.Discard"/> when it commits or rolls back, then <see cref="IPreparedWrite.Complete"/>. Everything that can<br/>
/// fail belongs in <see cref="Prepare"/>: serializing, writing, a full disk, a file another program holds.</remarks>
///<remarks>One memory image at a time uses a storage: what the store holds in memory is what the storage holds, which nothing but the<br/>
/// store changes, so a storage never reads back what it wrote. A storage that has a lock, to prevent concurrent access by other memory images, holds it with a<br/>
/// <see cref="StorageLock"/>: once disposed, it rejects every load and write, and releases its lock only when no write of it can still land.</remarks>
interface ITaggregateStorage : IAsyncDisposable
{
   ///<summary>The taggregate classes it stores: those declared for it where the store is composed.</summary>
   IReadOnlySet<Type> TaggregateClasses { get; }

   ///<summary>Every taggregate stored, read when the store is first used, and at each reload.</summary>
   IReadOnlyList<TaggregateSnapshot> LoadAll();

   ///<summary>Whether <paramref name="loaded"/>, a snapshot <see cref="LoadAll"/> has just given of a taggregate the store held,<br/>
   /// holds the state that <paramref name="heldSnapshot"/>, a snapshot of the instance the store held, holds: as the storage writes<br/>
   /// state, so that snapshot types need no equality. Called during reload for a snapshot whose class is the held instance's, and that<br/>
   /// isn't <see cref="TaggregateSnapshot.IsUnchangedSinceLastReadOrWrite"/>.</summary>
   bool HasSameState(TaggregateSnapshot loaded, object heldSnapshot);

   ///<summary>Prepares writing <paramref name="toSave"/>, the new and changed taggregates of a unit of work, and removing<br/>
   /// the taggregates whose ids are <paramref name="toDelete"/>, so that committing the write can't fail.</summary>
   IPreparedWrite Prepare(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete);

   ///<summary>Writes <paramref name="everything"/>, a snapshot of every taggregate of its classes that the store holds, anew, as one commit, outside any unit<br/>
   /// of work: <see cref="IMemoryImageStateStore.WriteAllToStorage"/>.</summary>
   void WriteAll(IReadOnlyList<TaggregateSnapshot> everything);
}
