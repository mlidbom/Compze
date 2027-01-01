using System.Buffers.Binary;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

namespace Compze.Teventive.MemoryImageStateStore._private.Tables;

///<summary>A row's version and its <see cref="SnapshotHash"/>, as listing the table gives them without the row's snapshot: they indicate whether a<br/>
/// load cache holds the taggregate as the row does.</summary>
sealed class RowStamp
{
   readonly int _version;
   readonly SnapshotHash _snapshotHash;

   RowStamp(int version, SnapshotHash snapshotHash)
   {
      _version = version;
      _snapshotHash = snapshotHash;
   }

   internal static RowStamp FromRow(ListedRow row) => new(row.Version, row.SnapshotHash);

   internal static RowStamp FromRow(TaggregateRow row) => new(row.Version, row.SnapshotHash);

   ///<summary>The stamp a load cache stores for the row (<see cref="CachedSnapshot.Stamp"/>): its version, in four bytes, then its snapshot's hash.</summary>
   internal byte[] ToLoadCacheStamp()
   {
      var stamp = new byte[sizeof(int) + SnapshotHash.Length];
      BinaryPrimitives.WriteInt32LittleEndian(stamp, _version);
      _snapshotHash.CopyTo(stamp.AsSpan(sizeof(int)));
      return stamp;
   }
}
