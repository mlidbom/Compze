using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>One row of a memory image state store's taggregate table: a taggregate's id, its class by its<br/>
/// <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TypeId"/>, its version, its snapshot as Compze's serializer of snapshots writes<br/>
/// it, and the hash the database stores for the snapshot.</summary>
sealed class TaggregateRow
{
   internal TaggregateRow(EntityId id, string typeId, int version, string snapshot, SnapshotHash snapshotHash)
   {
      Id = id;
      TypeId = typeId;
      Version = version;
      Snapshot = snapshot;
      SnapshotHash = snapshotHash;
   }

   internal EntityId Id { get; }
   internal string TypeId { get; }

   ///<summary>The taggregate's <see cref="ITaggregate.Version"/>.</summary>
   internal int Version { get; }

   ///<summary>The snapshot's JSON.</summary>
   internal string Snapshot { get; }

   internal SnapshotHash SnapshotHash { get; }
}
