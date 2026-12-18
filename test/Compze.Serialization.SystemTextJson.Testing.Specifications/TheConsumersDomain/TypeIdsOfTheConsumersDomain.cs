using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain.TypeIdsOfTheConsumersDomain))]

namespace Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheConsumersDomain : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<AnimalTevent.Born>("1d8b23ea-6150-4cf1-bc01-9ec6658a7dab")
         .Map<AnimalTevent.Named>("bef110a8-7133-4f15-b660-1996ed1a96cc")
         .MapOpenGeneric(typeof(AnimalTevent<>), "308b949e-822e-4ea8-a240-7130afe65d3e")
         .MapOpenGeneric(typeof(CatTevent<>), "877f43a0-b90d-4eea-a59f-9eca2b6596a9")
         .Map<FeedTheCat>("5e50e2d1-cd80-4695-9e47-962c29475543")
         .Map<CatPhoto>("f419c7aa-d0fe-445a-861c-19ef0a136646");
}
