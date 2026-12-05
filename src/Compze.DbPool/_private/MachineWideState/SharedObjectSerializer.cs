using Compze.DbPool._internal;
using Compze.Threading.Interprocess.ResourceAccess;
using MemoryPack;

namespace Compze.DbPool._private.MachineWideState;

class MemoryPackDbPoolStateSerializer : IInterprocessObjectSerializer<DbPoolState>
{
   internal static readonly MemoryPackDbPoolStateSerializer Instance = new();

   static MemoryPackDbPoolStateSerializer()
   {
      // Force JIT + formatter registration so the cost in profiling isn't attributed to the first real call.
      var warmup = MemoryPackSerializer.Serialize(new DbPoolState());
      MemoryPackSerializer.Deserialize<DbPoolState>(warmup);
   }

   public byte[] Serialize(DbPoolState instance) => MemoryPackSerializer.Serialize(instance);

   public DbPoolState Deserialize(byte[] data) => MemoryPackSerializer.Deserialize<DbPoolState>(data)
                                                ?? throw new InvalidDataException("The machine-wide state's file holds a null where the reservations should be.");
}
