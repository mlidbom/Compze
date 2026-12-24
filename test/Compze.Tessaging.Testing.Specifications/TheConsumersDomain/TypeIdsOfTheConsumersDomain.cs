using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Tessaging.Testing.Specifications.TheConsumersDomain.TypeIdsOfTheConsumersDomain))]

namespace Compze.Tessaging.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheConsumersDomain : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<FeedTheCat>("1115f927-1497-4fdf-8c0e-c11832c11fd1")
         .Map<TakeTheCatToTheVet>("13491db5-fe48-46a5-85eb-7d34d5827372");
}
