using Compze.Abstractions;
using Compze.SerializedData;
using JetBrains.Annotations;

namespace Compze.Teventive.MemoryImageStateStore.Testing.Specifications.TheConsumersDomain;

///<summary>A <see cref="Cat"/>'s whole state, as a memory image state store persists it. Its <see cref="Name"/> was stored as <c>Called</c><br/>
/// before version 2 of the assembly's serialized data.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class CatSnapshot(EntityId id, string name, Option<string> collar)
{
   public EntityId Id { get; } = id;
   [RenamedFrom("Called", version: 2)] public string Name { get; } = name;
   public Option<string> Collar { get; } = collar;
}
