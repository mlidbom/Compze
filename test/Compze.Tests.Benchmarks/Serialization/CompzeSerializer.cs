using Compze.DependencyInjection.Abstractions;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>Compze's serializers that the benchmarks compare.</summary>
public enum CompzeSerializer { Newtonsoft, SystemTextJson }

static class CompzeSerializerRegistrar
{
   extension(IComponentRegistrar @this)
   {
      ///<summary>Registers <paramref name="serializer"/>'s serializer of taggregate snapshots.</summary>
      internal IComponentRegistrar TaggregateSnapshotSerializerOf(CompzeSerializer serializer) => serializer switch
      {
         CompzeSerializer.Newtonsoft => @this.NewtonsoftTaggregateSnapshotSerializer(),
         CompzeSerializer.SystemTextJson => @this.SystemTextJsonTaggregateSnapshotSerializer(),
         _ => throw new ArgumentOutOfRangeException(nameof(serializer), serializer, null)
      };
   }
}
