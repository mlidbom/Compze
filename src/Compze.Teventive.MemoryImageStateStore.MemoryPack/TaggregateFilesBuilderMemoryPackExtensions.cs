using Compze.Abstractions;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Teventive.MemoryImageStateStore.MemoryPack._private;

namespace Compze.Teventive.MemoryImageStateStore.MemoryPack;

///<summary>Has a memory image state store with its storage in files start from a MemoryPack cache: <br/>
/// <c>files =&gt; files.UseMemoryPackCache().Taggregate(dependencies =&gt; new VocabNote(dependencies), folder: "vocab")</c>.</summary>
public static class TaggregateFilesBuilderMemoryPackExtensions
{
   extension(TaggregateFilesBuilder @this)
   {
      ///<summary>Has the store start from a cache of the snapshots its files held at an earlier start, stored with MemoryPack in the<br/>
      /// store's own folder, so that it reads only the files that are new, or whose length or last write time changed since.</summary>
      ///<remarks>Each class's snapshot type must be one MemoryPack serializes, such as a <c>[MemoryPackable]</c> class: asserted where<br/>
      /// the store is composed. Mark each <see cref="EntityId"/> member <c>[MemoryPackAllowSerialize]</c> so MemoryPack's source generator<br/>
      /// accepts it. The cache writes it as its <see cref="Guid"/>. An <see cref="ImmutableValueEqualityList{T}"/> member needs no attribute,<br/>
      /// even for <see cref="EntityId"/> items. Each item uses MemoryPack's formatter for its type.<br/>
      /// A change to a snapshot type's fields makes the store read every file of the class once, and write<br/>
      /// the cache anew. So does a power loss or a system crash while a store was open on the files, or within a minute of its writing a file,<br/>
      /// for every class, since it can tear a file and leave its length and last write time as they were: see<br/>
      /// <see cref="MemoryImageStateStoreBuilder.StoreInJsonFiles"/>.</remarks>
      public TaggregateFilesBuilder UseMemoryPackCache() => @this.UseLoadCache(new MemoryPackLoadCacheFormat());
   }
}
