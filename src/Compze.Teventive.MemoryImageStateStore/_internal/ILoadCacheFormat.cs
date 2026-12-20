namespace Compze.Teventive.MemoryImageStateStore._internal;

///<summary>How a load cache stores snapshots as bytes. A load cache lets a memory image state store start without reading and deserializing<br/>
/// what its storage holds of each taggregate unchanged since the cache was written: for each class, it holds the snapshots of an earlier<br/>
/// load, each with the key and stamp of what held it in the storage (<see cref="CachedSnapshot"/>).</summary>
///<remarks>A package of its own plugs one in through <see cref="TaggregateFilesBuilder"/>, such as Compze.Teventive.MemoryImageStateStore.MemoryPack:<br/>
/// what can hold a consumer's snapshots fast depends on a serializer the memory image state store doesn't depend on. The format only turns<br/>
/// snapshots into bytes and back. The store reads and writes the bytes, chooses which snapshots a load takes from the cache, and when to<br/>
/// write it anew.</remarks>
///<remarks>A class's cache is in parts, each of at most a fixed number of snapshots, which the store reads, and writes, on several threads at<br/>
/// once. The number of parts depends on how many snapshots the cache holds, never on the machine, so a cache loads in parallel on any machine.</remarks>
interface ILoadCacheFormat
{
   ///<summary>Asserts, where the store is composed, that the format can hold snapshots of <paramref name="snapshotType"/>.</summary>
   void AssertSupportsSnapshotType(Type snapshotType);

   ///<summary>The parts of <paramref name="content"/>, as <see cref="AssembleCache"/> wrote them, reading none of their snapshots: none if the<br/>
   /// content is of another format, such as an earlier version's, or holds snapshots of another shape of <paramref name="snapshotType"/>.</summary>
   IReadOnlyList<ReadOnlyMemory<byte>> ReadParts(byte[] content, Type snapshotType);

   ///<summary>The snapshots, of <paramref name="snapshotType"/>, that <paramref name="part"/>, one of <see cref="ReadParts"/>, holds. Called on several<br/>
   /// threads at once.</summary>
   IReadOnlyList<CachedSnapshot> DeserializeSnapshots(ReadOnlyMemory<byte> part, Type snapshotType);

   ///<summary>A part holding <paramref name="snapshots"/>, of <paramref name="snapshotType"/>. Called on several threads at once.</summary>
   byte[] SerializePart(IReadOnlyList<CachedSnapshot> snapshots, Type snapshotType);

   ///<summary>The content of a cache whose parts are <paramref name="parts"/>, as <see cref="SerializePart"/> wrote them, of snapshots of<br/>
   /// <paramref name="snapshotType"/>.</summary>
   byte[] AssembleCache(IReadOnlyList<byte[]> parts, Type snapshotType);
}
