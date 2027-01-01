using Compze.Teventive.MemoryImageStateStore._internal;
using MemoryPack;

namespace Compze.Teventive.MemoryImageStateStore.MemoryPack._private;

///<summary>What a part of the cache lists of each snapshot it holds: the key and the stamp of what held it in the storage, and its<br/>
/// taggregate's version, as <see cref="CachedSnapshot"/> has them.</summary>
[MemoryPackable]
sealed partial class CachedListing
{
   public string Key { get; init; } = "";

   public byte[] Stamp { get; init; } = [];

   public int Version { get; init; }

   internal static CachedListing FromSnapshot(CachedSnapshot snapshot) => new() { Key = snapshot.Key, Stamp = snapshot.Stamp, Version = snapshot.Version };

   ///<summary>The snapshot this lists, whose state, which the part holds apart from its listings, is <paramref name="snapshot"/>.</summary>
   internal CachedSnapshot ToCachedSnapshot(object snapshot) => new(Key, Stamp, Version, snapshot);
}
