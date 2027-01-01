using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>One row of a memory image state store's taggregate table as listing the table gives it, without its snapshot: the taggregate's id,<br/>
/// its class by its <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TypeId"/>, and its version and its snapshot's hash, which<br/>
/// indicate whether a load cache holds the taggregate as the row does.</summary>
sealed class ListedRow
{
   internal ListedRow(EntityId id, string typeId, int version, SnapshotHash snapshotHash)
   {
      Id = id;
      TypeId = typeId;
      Version = version;
      SnapshotHash = snapshotHash;
   }

   internal EntityId Id { get; }
   internal string TypeId { get; }

   ///<summary>The taggregate's <see cref="ITaggregate.Version"/>.</summary>
   internal int Version { get; }

   internal SnapshotHash SnapshotHash { get; }
}
