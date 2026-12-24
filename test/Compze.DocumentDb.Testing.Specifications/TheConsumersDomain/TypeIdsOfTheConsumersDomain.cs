using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.DocumentDb.Testing.Specifications.TheConsumersDomain.TypeIdsOfTheConsumersDomain))]

namespace Compze.DocumentDb.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
sealed class TypeIdsOfTheConsumersDomain : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map) =>
      map.Map<CatPhoto>("d10312c0-2703-4c2e-8421-7ec19868d0db");
}
