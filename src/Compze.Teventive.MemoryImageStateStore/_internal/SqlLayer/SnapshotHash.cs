using Compze.Contracts;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>The hash of a row's snapshot: SHA-256 of its text, which the database computes and keeps in the row whenever the snapshot is<br/>
/// written, whatever writes it, the store, a restored backup or a change by hand. The same for the same snapshot, and another for any other,<br/>
/// so a load cache that stamps each snapshot with it can't hold a row's snapshot stale.</summary>
sealed class SnapshotHash
{
   const int Length = 32;

   readonly byte[] _bytes;

   internal SnapshotHash(byte[] bytes)
   {
      Argument.Assert(bytes.Length == Length, () => $"A snapshot's hash is SHA-256, of {Length} bytes, and the row holds {bytes.Length}.");
      _bytes = bytes;
   }

   ///<summary>The stamp a load cache keeps of the row (<see cref="CachedSnapshot.Stamp"/>): the hash itself.</summary>
   internal byte[] AsALoadCacheStamp() => _bytes;
}
