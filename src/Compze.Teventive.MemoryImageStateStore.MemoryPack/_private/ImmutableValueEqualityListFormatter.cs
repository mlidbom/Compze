using Compze.SystemBX.CollectionsBX.GenericBX;
using MemoryPack;

namespace Compze.Teventive.MemoryImageStateStore.MemoryPack._private;

#pragma warning disable CA1812 // MemoryPack instantiates each closed formatter by reflection after RegisterGenericType.
///<summary>Writes an <see cref="ImmutableValueEqualityList{T}"/> in a snapshot as a list, so a snapshot can preserve its value equality<br/>
/// even though MemoryPack has no formatter of its own for this type.</summary>
///<remarks>A null collection header stands for <see langword="null"/>. Otherwise the count precedes the items in order, each<br/>
/// written and read by MemoryPack's formatter for <typeparamref name="T"/>. The list computes its hash code anew when read.</remarks>
sealed class ImmutableValueEqualityListFormatter<T> : MemoryPackFormatter<ImmutableValueEqualityList<T?>>
#pragma warning restore CA1812
{
   public override void Serialize<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, scoped ref ImmutableValueEqualityList<T?>? value)
   {
      if(value is null)
      {
         writer.WriteNullCollectionHeader();
         return;
      }

      var count = value.Count;
      writer.WriteCollectionHeader(count);
      var formatter = writer.GetFormatter<T>();
      for(var index = 0; index < count; index++) writer.WriteValueWithFormatter(formatter, value[index]);
   }

   public override void Deserialize(ref MemoryPackReader reader, scoped ref ImmutableValueEqualityList<T?>? value)
   {
      if(!reader.TryReadCollectionHeader(out var count))
      {
         value = null;
         return;
      }

      var items = new T?[count];
      var formatter = reader.GetFormatter<T>();
      for(var index = 0; index < count; index++) reader.ReadValueWithFormatter(formatter, ref items[index]);
      value = ImmutableValueEqualityList.Create(items);
   }
}
