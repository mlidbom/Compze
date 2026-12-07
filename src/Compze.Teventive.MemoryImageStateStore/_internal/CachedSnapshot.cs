namespace Compze.Teventive.MemoryImageStateStore._internal;

///<summary>A snapshot as a load cache holds it: with the key and the stamp of what held it in the storage. The key is unique within the class, such<br/>
/// as the file's path relative to the class's folder. The stamp changes whenever what the storage holds under the key does, such as the file's<br/>
/// length and last write time. A load takes the snapshot from the cache only where the storage holds the key with the same stamp.</summary>
sealed class CachedSnapshot
{
   internal CachedSnapshot(string key, byte[] stamp, object snapshot)
   {
      Key = key;
      Stamp = stamp;
      Snapshot = snapshot;
   }

   internal string Key { get; }

   ///<summary>What the storage defines as the stamp, as bytes, which the load cache keeps as they are.</summary>
   internal byte[] Stamp { get; }

   internal object Snapshot { get; }
}
