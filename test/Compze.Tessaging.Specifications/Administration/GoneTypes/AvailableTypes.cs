using Compze.DependencyInjection.Abstractions;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The assemblies whose tessage types an endpoint's code has at one of its starts. A type it doesn't map is gone from its code.</summary>
[Flags]
public enum AvailableTypes
{
   ///<summary>The tessage types of this specification assembly.</summary>
   Specifications = 1,

   ///<summary>The tessage types of Compze.Tests.AbstractionsOnlyTapi.</summary>
   Tapi = 2,
   All = Specifications | Tapi
}

static class AvailableTypesRegistrar
{
   ///<summary>Maps the tessage types of the assemblies in <paramref name="types"/>.</summary>
   internal static void RequireMappingsOf(this IComponentRegistrar registrar, AvailableTypes types)
   {
      if(types.HasFlag(AvailableTypes.Specifications)) registrar.RequireTessagingSpecificationTypeMappings();
      if(types.HasFlag(AvailableTypes.Tapi)) registrar.RequireMappedTypesFromAssemblyContaining<GuestArrived>();
   }
}
