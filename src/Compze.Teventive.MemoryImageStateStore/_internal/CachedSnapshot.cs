namespace Compze.Teventive.MemoryImageStateStore._internal;

///<summary>A snapshot as a load cache holds it: with its taggregate's version, and with the key and the stamp of what held them in the<br/>
/// storage. The key is unique within the class, such as the file's path relative to the class's folder. The stamp changes whenever what<br/>
/// the storage holds under the key does, such as the file's length and last write time. A load takes the snapshot and the version from<br/>
/// the cache only where the storage holds the key with the same stamp.</summary>
sealed class CachedSnapshot
{
   internal CachedSnapshot(string key, byte[] stamp, int version, object snapshot)
   {
      Key = key;
      Stamp = stamp;
      Version = version;
      Snapshot = snapshot;
   }

   internal string Key { get; }

   ///<summary>What the storage defines as the stamp, as bytes, which the load cache stores unchanged.</summary>
   internal byte[] Stamp { get; }

   ///<summary>The taggregate's <see cref="ITaggregate.Version"/> when the snapshot was taken.</summary>
   internal int Version { get; }

   internal object Snapshot { get; }
}
