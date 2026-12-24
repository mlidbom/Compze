using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tessaging.Testing.Specifications.TheConsumersDomain.TypeIdsOfTheConsumersDomain))]

namespace Compze.Tessaging.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheConsumersDomain : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<FeedTheCat>("1115f927-1497-4fdf-8c0e-c11832c11fd1")
         .Map<CatFed>("9cdb9c2e-811a-4d0e-927b-b844dc98713d")
         .MapOpenGeneric(typeof(FeedingAppTevent<>), "62beb19b-141d-48f3-85d4-f649ac7fd2ab")
         .Map<TakeTheCatToTheVet>("13491db5-fe48-46a5-85eb-7d34d5827372");
}
