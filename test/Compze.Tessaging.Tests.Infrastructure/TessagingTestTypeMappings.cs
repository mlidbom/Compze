using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tessaging.Tests.Infrastructure;

public static class TessagingTestTypeMappings
{
   ///<summary>Requires the type identity of the Compze.Tessaging.Tests.Infrastructure assembly: the tessages of its shared endpoints.</summary>
   public static IComponentRegistrar RequireTessagingTestTypeMappings(this IComponentRegistrar @this) =>
      @this.RequireMappedTypesFromAssemblyContaining<AssemblyTypeMapper>();
}
