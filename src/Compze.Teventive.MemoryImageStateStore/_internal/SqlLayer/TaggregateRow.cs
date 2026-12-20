using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>One row of a memory image state store's taggregate table: a taggregate's id, its class by its<br/>
/// <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TypeId"/>, its snapshot as Compze's serializer of snapshots writes it, and the<br/>
/// hash the database stores for the snapshot.</summary>
sealed class TaggregateRow
{
   internal TaggregateRow(EntityId id, string typeId, string snapshot, SnapshotHash snapshotHash)
   {
      Id = id;
      TypeId = typeId;
      Snapshot = snapshot;
      SnapshotHash = snapshotHash;
   }

   internal EntityId Id { get; }
   internal string TypeId { get; }

   ///<summary>The snapshot's JSON.</summary>
   internal string Snapshot { get; }

   internal SnapshotHash SnapshotHash { get; }
}
