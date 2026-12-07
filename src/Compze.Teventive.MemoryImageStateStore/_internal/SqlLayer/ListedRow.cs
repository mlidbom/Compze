using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>One row of a memory image state store's taggregate table as listing the table gives it, without its snapshot: the taggregate's id,<br/>
/// its class by the name declared for it, and its snapshot's hash, which tells whether a load cache holds the snapshot as the row does.</summary>
sealed class ListedRow
{
   internal ListedRow(EntityId id, string className, SnapshotHash snapshotHash)
   {
      Id = id;
      ClassName = className;
      SnapshotHash = snapshotHash;
   }

   internal EntityId Id { get; }
   internal string ClassName { get; }
   internal SnapshotHash SnapshotHash { get; }
}
