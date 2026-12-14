using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tests.Performance.Internals.AssemblyTypeMapper))]

namespace Compze.Tests.Performance.Internals;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
   {
      map.Map<Serialization.TestTevent>("7b513dd1-e697-4544-83c3-06c17819eaeb")
         .Map<Tessaging.Hypermedia.PerformanceTestBase.MyRemoteTuery>("1061c1d5-f5cd-4885-88ad-1fd48d405ff0")
         .Map<Tessaging.ExactlyOnce.ThroughputTommand>("90ab2e1f-707f-48dd-b2f6-532f9bb36697")
         .Map<Tessaging.ExactlyOnce.IThroughputTevent>("b39949f3-976f-43af-a6e9-d7744e06c0f3")
         .Map<Tessaging.ExactlyOnce.IThroughputTevent.Published>("8f6065eb-a9ec-44b8-87ac-4041fb69eaa3")
         .Map<Tessaging.ExactlyOnce.ThroughputTevent>("57d43b78-5fd4-4d72-90f9-b89abf4ab4db")
         .Map<Tessaging.ExactlyOnce.IKeyedThroughputTevent>("0d6f7a51-2f0c-4a5e-9a0b-6f1f6b3c8e01")
         .Map<Tessaging.ExactlyOnce.IKeyedThroughputTevent.Published>("4b9d1c73-8e2a-4f6d-b1c5-2a7e9d0f3b02")
         .Map<Tessaging.ExactlyOnce.KeyedThroughputTevent>("9c3e5f17-6a4b-4d8c-a2e1-7b0c4d5e6f03")
         .Map<Tessaging.ExactlyOnce.IDownstreamThroughputTevent>("2e7a9b40-1c5d-4e8f-9a3b-5c6d7e8f9a04")
         .Map<Tessaging.ExactlyOnce.IDownstreamThroughputTevent.Published>("6f1b3d52-4e7a-4c9b-8d2e-0a1b2c3d4e05")
         .Map<Tessaging.ExactlyOnce.DownstreamThroughputTevent>("a84c6e19-3b2d-4f7a-b5c8-9e0f1a2b3c06");
   }
}
