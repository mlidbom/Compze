using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Abstractions._private.AssemblyTypeMapper))]

namespace Compze.Abstractions._private;

class AssemblyTypeMapper : IAssemblyTypeMapper
{
   ///<summary>The GUID of <c>TentityId</c>, merged into <see cref="EntityId"/>, which what was stored with it is read as.</summary>
   const string RetiredTentityId = "a1d63763-f934-493b-ae92-aeb2f15368b7";
   ///<summary>The GUID of <c>TaggregateId</c>, merged into <see cref="EntityId"/>, which what was stored with it is read as.</summary>
   const string RetiredTaggregateId = "5d87bfa3-5f88-4d3b-8971-c994757286ce";

   public void Map(IAssemblyTypeMappingRegistrar map)
   {
      map.Map<EntityId>("ba8578e1-f907-4470-ba0e-9c7606996581")
         .ReadRetiredTypeAs<EntityId>(RetiredTentityId)
         .ReadRetiredTypeAs<EntityId>(RetiredTaggregateId);
   }
}
