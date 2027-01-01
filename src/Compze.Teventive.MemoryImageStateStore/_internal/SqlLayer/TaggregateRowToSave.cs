using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>What a commit writes to the row of a taggregate it adds or changes: its class by its<br/>
/// <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TypeId"/>, its version, and its snapshot as Compze's serializer of snapshots<br/>
/// writes it.</summary>
sealed class TaggregateRowToSave
{
   internal TaggregateRowToSave(EntityId id, string typeId, int version, string snapshot)
   {
      Id = id;
      TypeId = typeId;
      Version = version;
      Snapshot = snapshot;
   }

   internal EntityId Id { get; }
   internal string TypeId { get; }

   ///<summary>The taggregate's <see cref="ITaggregate.Version"/>.</summary>
   internal int Version { get; }

   internal string Snapshot { get; }
}
