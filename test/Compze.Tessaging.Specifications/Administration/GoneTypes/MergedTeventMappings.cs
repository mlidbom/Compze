using Compze.Abstractions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The mapping of <see cref="PatronArrived"/> before and after it was merged into <see cref="RegularArrived"/>, which what was stored<br/>
/// as a <see cref="PatronArrived"/> is read as from then on.</summary>
static class MergedTeventMappings
{
   //An assembly has one mapper, which runs synchronously as a type map is built: only a map built here has the merged mapping.
   [ThreadStatic] static bool _isMerged;

   ///<summary>The type map of an endpoint whose code has every type of this assembly, with <see cref="PatronArrived"/> merged.</summary>
   internal static ITypeMap BuildMerged()
   {
      _isMerged = true;
      try
      {
         return new TypeMapBuilder().MapTypesFromAssemblyContaining<EntityId>()
                                    .MapTypesFromAssemblyContaining<IExactlyOnceTevent>()
                                    .MapTypesFromAssemblyContaining<ExactlyOnceEndpoint>()
                                    .MapTypesFromAssemblyContaining<GuestArrived>()
                                    .MapTypesFromAssemblyContaining<AssemblyTypeMapper>()
                                    .Build();
      }
      finally
      {
         _isMerged = false;
      }
   }

   internal static void Declare(IAssemblyTypeMappingRegistrar map)
   {
      const string patronArrived = "3f0c7a52-8c1e-4b9d-a6f4-52d7e8b10c93";
      if(_isMerged) map.ReadRetiredTypeAs<RegularArrived>(patronArrived);
      else map.Map<PatronArrived>(patronArrived);
   }
}
