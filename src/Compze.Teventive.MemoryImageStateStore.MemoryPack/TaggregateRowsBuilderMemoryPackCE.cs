using Compze.Abstractions;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Teventive.MemoryImageStateStore.MemoryPack._private;

namespace Compze.Teventive.MemoryImageStateStore.MemoryPack;

///<summary>Has a memory image state store kept in tables start from a MemoryPack cache:<br/>
/// <c>rows.StartingFromAMemoryPackCache(new DirectoryInfo(cacheFolder)).ClassNamed&lt;VocabNote&gt;("vocab")</c>.</summary>
public static class TaggregateRowsBuilderMemoryPackCE
{
   extension(TaggregateRowsBuilder @this)
   {
      ///<summary>Has the store start from a cache of the snapshots its rows held at an earlier start, kept with MemoryPack in <paramref name="folder"/>,<br/>
      /// so that a start reads each row's id and the hash of its snapshot, and the snapshots of only the rows that are new or changed since.</summary>
      ///<remarks>Each class's snapshot type must be one MemoryPack serializes, such as a <c>[MemoryPackable]</c> class: asserted where the store<br/>
      /// is composed. Mark each <see cref="EntityId"/> member <c>[MemoryPackAllowSerialize]</c> so MemoryPack's source generator accepts it.<br/>
      /// The cache writes it as its <see cref="Guid"/>. An <see cref="ImmutableValueEqualityList{T}"/> member needs no attribute, even for<br/>
      /// <see cref="EntityId"/> items. Each item uses MemoryPack's formatter for its type.<br/>
      /// <paramref name="folder"/> is the store's own. The cache keeps a file for each class there, using the same identifier as in the rows,<br/>
      /// and writes it whole after a start that read any row or found one gone. A change to a snapshot type's fields makes the store read<br/>
      /// every row of the class once, and write the cache anew.<br/>
      /// The database computes each row's hash whenever the row is written, whatever writes it, so a restored backup or a row changed by hand<br/>
      /// is read, never taken stale from the cache: see<br/>
      /// <see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>.</remarks>
      public TaggregateRowsBuilder StartingFromAMemoryPackCache(DirectoryInfo folder)
      {
         //review-naming: StartingFromAMemoryPackCache(folder), the rows' counterpart of the files' StartingFromAMemoryPackCache(), whose cache
         //   is in the store's own folder.
         return @this.StartFrom(new MemoryPackLoadCacheFormat(), folder);
      }
   }
}
