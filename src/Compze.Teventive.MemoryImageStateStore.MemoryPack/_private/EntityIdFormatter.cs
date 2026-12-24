using Compze.Abstractions;
using Compze.Internals.Contracts;
using MemoryPack;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore.MemoryPack._private;

///<summary>Has MemoryPack write an <see cref="EntityId"/> in a snapshot as the <see cref="Guid"/> it is, so that a snapshot type can hold one:<br/>
/// MemoryPack writes only its own types and those its source generator wrote a formatter for, and <see cref="EntityId"/> is neither.</summary>
///<remarks>A consumer marks each <see cref="EntityId"/> member of its snapshot type <c>[MemoryPackAllowSerialize]</c>, so the generator lets it<br/>
/// pass: the generated formatter then requests this formatter from MemoryPack, which <see cref="MemoryPackLoadCacheFormat"/> registers.</remarks>
///<remarks>It writes the bytes MemoryPack writes for a <c>[MemoryPackable]</c> class whose one member is the <see cref="Guid"/>: an object header<br/>
/// of one member, then the <see cref="Guid"/>, and a null object header for <see langword="null"/>.</remarks>
sealed class EntityIdFormatter : MemoryPackFormatter<EntityId>
{
   internal static readonly EntityIdFormatter Instance = new();

   EntityIdFormatter() {}

   public override void Serialize<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, scoped ref EntityId? value)
   {
      if(value is null)
      {
         writer.WriteNullObjectHeader();
         return;
      }

      writer.WriteObjectHeader(1);
      writer.WriteUnmanaged(value.Value);
   }

   public override void Deserialize(ref MemoryPackReader reader, scoped ref EntityId? value)
   {
      if(!reader.TryReadObjectHeader(out var memberCount))
      {
         value = null;
         return;
      }

      State.Assert(memberCount == 1);
      value = new EntityId(reader.ReadUnmanaged<Guid>());
   }
}
