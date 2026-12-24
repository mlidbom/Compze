using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Tests.Infrastructure;
using Compze.Tests.Common;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.Integration;

public static class IntegrationTestTypeMappings
{
   /// <summary>Requires the shared test domains (Compze.Tests.Common and Compze.Tessaging.Tests.Infrastructure) plus this assembly's own type identity.</summary>
   public static IComponentRegistrar RequireIntegrationTestTypeMappings(this IComponentRegistrar @this) =>
      @this.RequireCommonTestTypeMappings()
           .RequireTessagingTestTypeMappings()
           .RequireMappedTypesFromAssemblyContaining<AssemblyTypeMapper>();
}
