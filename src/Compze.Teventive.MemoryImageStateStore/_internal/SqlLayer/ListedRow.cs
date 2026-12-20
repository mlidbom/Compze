using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>One row of a memory image state store's taggregate table as listing the table gives it, without its snapshot: the taggregate's id,<br/>
/// its class by its <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TypeId"/>, and its snapshot's hash, which indicates whether a<br/>
/// load cache holds the snapshot as the row does.</summary>
sealed class ListedRow
{
   internal ListedRow(EntityId id, string typeId, SnapshotHash snapshotHash)
   {
      Id = id;
      TypeId = typeId;
      SnapshotHash = snapshotHash;
   }

   internal EntityId Id { get; }
   internal string TypeId { get; }
   internal SnapshotHash SnapshotHash { get; }
}
