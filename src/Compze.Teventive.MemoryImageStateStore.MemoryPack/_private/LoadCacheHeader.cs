using MemoryPack;

namespace Compze.Teventive.MemoryImageStateStore.MemoryPack._private;

///<summary>The first part of the MemoryPack cache of one class: the fingerprint of the snapshot type it was written for, and the length of<br/>
/// each part that follows it, in order.</summary>
[MemoryPackable]
sealed partial class LoadCacheHeader
{
   ///<summary>The <see cref="SnapshotTypeShape.GetFingerprint"/> of the snapshot type the snapshots were written as.</summary>
   public string Fingerprint { get; init; } = "";

   public List<int> PartLengths { get; init; } = [];
}
