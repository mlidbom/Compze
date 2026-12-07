using MemoryPack;

namespace Compze.Teventive.MemoryImageStateStore.MemoryPack._private;

///<summary>What a part of the cache lists of each snapshot it holds: the key and the stamp of what held it in the storage, as<br/>
/// <see cref="Compze.Teventive.MemoryImageStateStore._internal.CachedSnapshot"/> has them.</summary>
[MemoryPackable]
sealed partial class CachedListing
{
   public string Key { get; init; } = "";

   public byte[] Stamp { get; init; } = [];
}
