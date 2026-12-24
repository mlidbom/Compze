using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tessaging.PerformanceSpecifications;

static class PerformanceSpecificationTypeMappings
{
   ///<summary>Requires the type identity of this assembly's tessages.</summary>
   internal static IComponentRegistrar RequirePerformanceSpecificationTypeMappings(this IComponentRegistrar @this) =>
      @this.RequireMappedTypesFromAssemblyContaining<AssemblyTypeMapper>();
}
