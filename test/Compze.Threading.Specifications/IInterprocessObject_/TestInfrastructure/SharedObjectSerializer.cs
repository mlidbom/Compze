using Compze.Contracts;
using Compze.Threading.Interprocess.ResourceAccess;
using System.Text.Json;

namespace Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;

class SharedObjectSerializer : IInterprocessObjectSerializer<SharedObject>
{
   static SharedObjectSerializer()
   {
      // Force JIT + formatter registration so the cost in profiling isn't attributed to the first real call.
      var warmup = JsonSerializer.SerializeToUtf8Bytes(new SharedObject());
      JsonSerializer.Deserialize<SharedObject>(warmup);
   }

   public byte[] Serialize(SharedObject instance) => JsonSerializer.SerializeToUtf8Bytes(instance);

   public SharedObject Deserialize(byte[] data) => JsonSerializer.Deserialize<SharedObject>(data)._assert().NotNull();
}
