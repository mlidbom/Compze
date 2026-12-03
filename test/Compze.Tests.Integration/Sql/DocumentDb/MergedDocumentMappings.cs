using Compze.Abstractions;
using Compze.TypeIdentifiers;

namespace Compze.Tests.Integration.Sql.DocumentDb;

static class MergedDocumentMappings
{
   internal sealed class OrderPlaced : IEntity
   {
      public EntityId Id { get; set; } = EntityId.New();
      public string Description { get; set; } = "";
   }

   internal sealed class OrderAccepted : IEntity
   {
      public EntityId Id { get; set; } = EntityId.New();
      public string Description { get; set; } = "";
   }

   // The assembly mapper runs synchronously. Each specification builds the same assembly's declarations
   // as they appeared in two deployments, without changing another specification's map.
   internal enum PlacedMapping { Original, Retired, Absent }
   [ThreadStatic] static PlacedMapping _placedMapping;

   internal static ITypeMap Build(PlacedMapping placedMapping)
   {
      _placedMapping = placedMapping;
      try
      {
         return new TypeMapBuilder().MapTypesFromAssemblyContaining<AssemblyTypeMapper>().Build();
      }
      finally
      {
         _placedMapping = PlacedMapping.Original;
      }
   }

   internal static void Declare(IAssemblyTypeMappingRegistrar map)
   {
      const string placed = "6a85b8fb-057c-4817-8714-93b0f48af678";
      map.Map<OrderAccepted>("15024f1b-e230-44cd-a700-a752e9072970");
      if(_placedMapping == PlacedMapping.Original) map.Map<OrderPlaced>(placed);
      if(_placedMapping == PlacedMapping.Retired) map.ReadRetiredTypeAs<OrderAccepted>(placed);
   }
}
