using Compze.Abstractions;

namespace Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;

///<summary>One row of a memory image state store's taggregate table: a taggregate's id, its class by the name declared for it, and its<br/>
/// snapshot as Compze's serializer of snapshots writes it.</summary>
sealed class TaggregateRow
{
   internal TaggregateRow(TaggregateId id, string className, string snapshot)
   {
      Id = id;
      ClassName = className;
      Snapshot = snapshot;
   }

   internal TaggregateId Id { get; }
   internal string ClassName { get; }

   ///<summary>The snapshot's JSON.</summary>
   internal string Snapshot { get; }
}
