using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>What a commit writes to the row of a taggregate it adds or changes: its class by the name declared for it, and its snapshot as<br/>
/// Compze's serializer of snapshots writes it.</summary>
sealed class TaggregateRowToSave
{
   internal TaggregateRowToSave(TaggregateId id, string className, string snapshot)
   {
      Id = id;
      ClassName = className;
      Snapshot = snapshot;
   }

   internal TaggregateId Id { get; }
   internal string ClassName { get; }
   internal string Snapshot { get; }
}
