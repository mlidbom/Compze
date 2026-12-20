using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>What a commit writes to the row of a taggregate it adds or changes: its class by its<br/>
/// <see cref="IMemoryImageStateStoreSqlLayer.TableSchemaStrings.TypeId"/>, and its snapshot as Compze's serializer of snapshots writes it.</summary>
sealed class TaggregateRowToSave
{
   internal TaggregateRowToSave(EntityId id, string typeId, string snapshot)
   {
      Id = id;
      TypeId = typeId;
      Snapshot = snapshot;
   }

   internal EntityId Id { get; }
   internal string TypeId { get; }
   internal string Snapshot { get; }
}
