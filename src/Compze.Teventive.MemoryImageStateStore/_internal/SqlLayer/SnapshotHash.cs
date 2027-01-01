using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>The hash of a row's snapshot: SHA-256 of its text, which the database computes and stores in the row whenever the snapshot is<br/>
/// written, whatever writes it, the store, a restored backup or a change by hand. The same for the same snapshot, and another for any other,<br/>
/// so a load cache whose stamp of each row includes it can't hold a row's snapshot stale.</summary>
sealed class SnapshotHash
{
   internal const int Length = 32;

   readonly byte[] _bytes;

   internal SnapshotHash(byte[] bytes)
   {
      Argument.Assert(bytes.Length == Length, $"A snapshot's hash is SHA-256, of {Length} bytes, and the row holds {bytes.Length}.");
      _bytes = bytes;
   }

   internal void CopyTo(Span<byte> destination) => _bytes.CopyTo(destination);
}
