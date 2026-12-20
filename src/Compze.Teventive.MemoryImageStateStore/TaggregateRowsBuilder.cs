using Compze.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._private.Tables;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares, for a memory image state store with its storage in the domain database's tables<br/>
/// (<see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>), the cache the store starts from, if any.</summary>
///<remarks>A cache is plugged in by a package of its own, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's<br/>
/// <c>StartingFromAMemoryPackCache(folder)</c>.</remarks>
public sealed class TaggregateRowsBuilder
{
   internal TaggregateRowsBuilder() {}

   ///<summary>The cache the store starts from, if a package of its own plugged one in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack.</summary>
   internal LoadCacheOfTheRows? LoadCache { get; private set; }

   ///<summary>Has the store start from a cache in <paramref name="format"/>, stored in <paramref name="folder"/>, reading the snapshots of only the<br/>
   /// rows that changed since it was written.</summary>
   internal TaggregateRowsBuilder StartFrom(ILoadCacheFormat format, DirectoryInfo folder)
   {
      State.Assert(LoadCache == null, () => "A cache for the store's start is declared twice.");
      LoadCache = new LoadCacheOfTheRows(format, folder);
      return this;
   }
}
