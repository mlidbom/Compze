using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>One row of a memory image state store's taggregate table: a taggregate's id, its class by the name declared for it, its<br/>
/// snapshot as Compze's serializer of snapshots writes it, and the hash the database keeps of the snapshot.</summary>
sealed class TaggregateRow
{
   internal TaggregateRow(EntityId id, string className, string snapshot, SnapshotHash snapshotHash)
   {
      Id = id;
      ClassName = className;
      Snapshot = snapshot;
      SnapshotHash = snapshotHash;
   }

   internal EntityId Id { get; }
   internal string ClassName { get; }

   ///<summary>The snapshot's JSON.</summary>
   internal string Snapshot { get; }

   internal SnapshotHash SnapshotHash { get; }
}
