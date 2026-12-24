using Compze.Internals.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._private.Tables;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares, for a memory image state store with its storage in the domain database's tables<br/>
/// (<see cref="MemoryImageStateStoreBuilder.StoreInDomainDatabase"/>), the cache the store starts from, if any.</summary>
///<remarks>A cache is plugged in by a package of its own, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's<br/>
/// <c>UseMemoryPackCache(folder)</c>.</remarks>
public sealed class TaggregateRowsBuilder
{
   internal TaggregateRowsBuilder() {}

   ///<summary>The cache the store starts from, if a package of its own plugged one in, such as Compze.Teventive.MemoryImageStateStore.MemoryPack.</summary>
   internal RowLoadCache? LoadCache { get; private set; }

   ///<summary>Has the store start from a cache in <paramref name="format"/>, stored in <paramref name="folder"/>, reading the snapshots of only the<br/>
   /// rows that changed since it was written.</summary>
   internal TaggregateRowsBuilder UseLoadCache(ILoadCacheFormat format, DirectoryInfo folder)
   {
      State.Assert(LoadCache == null, () => "A cache for the store's start is declared twice.");
      LoadCache = new RowLoadCache(format, folder);
      return this;
   }
}
