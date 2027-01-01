using System.Buffers.Binary;
using Compze.Abstractions;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore._private.Files;
using Compze.Teventive.MemoryImageStateStore._private.Storage;

namespace Compze.Teventive.MemoryImageStateStore._private.Tables;

///<summary>The load cache (<see cref="ILoadCacheFormat"/>) of a memory image state store with its storage in tables: a file for each class, in a folder the<br/>
/// consumer declares, holding the snapshots of the class's rows at an earlier load, each by its taggregate's id and stamped with its<br/>
/// version and its <see cref="SnapshotHash"/>. A load takes a row's snapshot from it only where the row has the version and the hash the<br/>
/// cache holds.</summary>
///<remarks>Since the database computes the hash whenever a row is written, whatever writes it, the cache can't hold a row stale: not after a<br/>
/// restored backup, nor a change by hand, nor a commit whose outcome was in doubt. A cache of another database's rows can cost a full read of<br/>
/// the rows, never a wrong snapshot.</remarks>
sealed class RowLoadCache
{
   const string Extension = ".load-cache";
   const string TemporaryFileExtension = ".being-written";

   readonly DirectoryInfo _folder;

   ///<summary>The cache in <paramref name="format"/>, in <paramref name="folder"/>.</summary>
   internal RowLoadCache(ILoadCacheFormat format, DirectoryInfo folder)
   {
      Format = format;
      _folder = folder;
   }

   internal ILoadCacheFormat Format { get; }

   ///<summary>The key a row's snapshot has in the cache: its taggregate's id.</summary>
   internal static string GetKey(EntityId id) => id.Value.ToString("N");

   ///<summary>The stamp a row has in the cache (<see cref="CachedSnapshot.Stamp"/>): <paramref name="version"/>, its taggregate's version, in four<br/>
   /// bytes, then <paramref name="snapshotHash"/>.</summary>
   internal static byte[] GetStamp(int version, SnapshotHash snapshotHash)
   {
      var stamp = new byte[sizeof(int) + SnapshotHash.Length];
      BinaryPrimitives.WriteInt32LittleEndian(stamp, version);
      snapshotHash.CopyTo(stamp.AsSpan(sizeof(int)));
      return stamp;
   }

   ///<summary>What the cache holds of the rows of the class whose TypeId is <paramref name="typeId"/>, as the rows hold it, whose snapshots are of<br/>
   /// <paramref name="snapshotType"/>, its parts read on <paramref name="threads"/>: nothing before its first write. Whatever fails is rethrown<br/>
   /// naming the file, and saying to delete it.</summary>
   internal CachedClassSnapshots LoadClassSnapshots(string typeId, Type snapshotType, LoadingThreads threads)
   {
      var file = GetFilePath(typeId);
      try
      {
         return CachedClassSnapshots.FromContent(File.Exists(file) ? File.ReadAllBytes(file) : null, Format, snapshotType, threads);
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't read its load cache {file}: {exception.Message} Delete it, and the store starts by reading every row.", exception);
      }
   }

   ///<summary>Writes <paramref name="content"/> as the cache of the rows of the class whose TypeId is <paramref name="typeId"/>: whole, under a temporary<br/>
   /// name, flushed to the disk, then renamed over the cache written before. So a crash, a power loss or a system crash leaves the one or the<br/>
   /// other, never a torn file.</summary>
   internal void Write(string typeId, byte[] content)
   {
      var file = GetFilePath(typeId);
      var temporaryFile = file + TemporaryFileExtension;
      Directory.CreateDirectory(_folder.FullName);
      using(var stream = new FileStream(temporaryFile, FileMode.Create, FileAccess.Write, FileShare.None))
      {
         stream.Write(content);
         stream.Flush(flushToDisk: true);
      }

      FileOperationRetry.RetryOnFileContention(() => File.Move(temporaryFile, file, overwrite: true));
   }

   ///<summary>The file of the class whose TypeId is <paramref name="typeId"/>: named by it, escaped for the file system, and each upper-case letter<br/>
   /// after a <c>^</c>, so that TypeIds that differ only in case, which a file system that ignores case, as Windows' does, can't distinguish, name<br/>
   /// files of their own.</summary>
   string GetFilePath(string typeId) =>
      Path.Combine(_folder.FullName, string.Concat(Uri.EscapeDataString(typeId).Select(it => char.IsUpper(it) ? $"^{it}" : it.ToString())) + Extension);
}
