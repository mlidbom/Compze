
using System.Buffers.Binary;
using Compze.Teventive.MemoryImageStateStore._internal;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>A file's length and last write time, as listing its folder gives them without opening it: they indicate whether the file has<br/>
/// changed since they were taken. Equal to another of the same length and last write time.</summary>
sealed class FileStamp : IEquatable<FileStamp>
{
   readonly long _length;
   readonly DateTime _lastWriteTimeUtc;

   internal FileStamp(long length, DateTime lastWriteTimeUtc)
   {
      _length = length;
      _lastWriteTimeUtc = lastWriteTimeUtc;
   }

   internal static FileStamp FromFile(ListedFile file) => new(file.Length, file.LastWriteTimeUtc);

   ///<summary>Whether the file was last written before <paramref name="timeUtc"/>.</summary>
   internal bool IsWrittenBefore(DateTime timeUtc) => _lastWriteTimeUtc < timeUtc;

   ///<summary>The stamp a load cache stores for the file (<see cref="CachedSnapshot.Stamp"/>): its length, then the ticks of its last write<br/>
   /// time, in eight bytes each.</summary>
   internal byte[] ToLoadCacheStamp()
   {
      var stamp = new byte[2 * sizeof(long)];
      BinaryPrimitives.WriteInt64LittleEndian(stamp, _length);
      BinaryPrimitives.WriteInt64LittleEndian(stamp.AsSpan(sizeof(long)), _lastWriteTimeUtc.Ticks);
      return stamp;
   }

   public bool Equals(FileStamp? other) => other != null && other._length == _length && other._lastWriteTimeUtc == _lastWriteTimeUtc;

   public override bool Equals(object? obj) => Equals(obj as FileStamp);

   public override int GetHashCode() => HashCode.Combine(_length, _lastWriteTimeUtc);
}
