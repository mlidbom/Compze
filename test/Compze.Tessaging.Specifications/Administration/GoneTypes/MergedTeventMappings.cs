using Compze.Abstractions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The mappings of <see cref="PatronArrived"/> and <see cref="AnnouncedVisit"/> before and after they were merged into<br/>
/// <see cref="RegularArrived"/> and <see cref="RecordedVisit"/>, which what was stored as either is read as from then on.</summary>
static class MergedTeventMappings
{
   //An assembly has one mapper, which runs synchronously as a type map is built: only a map built here has the merged mapping.
   [ThreadStatic] static bool _isMerged;

   ///<summary>The type map of an endpoint whose code has every type of this assembly, with <see cref="PatronArrived"/> and<br/>
   /// <see cref="AnnouncedVisit"/> merged.</summary>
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
      const string announcedVisit = "c60b8e17-2f4d-4a93-9d5c-81e7a3f06b2d";
      if(_isMerged) map.ReadRetiredTypeAs<RegularArrived>(patronArrived).ReadRetiredTypeAs<RecordedVisit>(announcedVisit);
      else map.Map<PatronArrived>(patronArrived).Map<AnnouncedVisit>(announcedVisit);
   }
}
