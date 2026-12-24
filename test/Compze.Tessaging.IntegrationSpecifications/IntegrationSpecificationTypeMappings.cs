using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Tests.Infrastructure;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tessaging.IntegrationSpecifications;

public static class IntegrationSpecificationTypeMappings
{
   ///<summary>Requires the type identity of the shared endpoints' tessages, in Compze.Tessaging.Tests.Infrastructure, and of this assembly.</summary>
   public static IComponentRegistrar RequireIntegrationSpecificationTypeMappings(this IComponentRegistrar @this) =>
      @this.RequireTessagingTestTypeMappings()
           .RequireMappedTypesFromAssemblyContaining<AssemblyTypeMapper>();
}
