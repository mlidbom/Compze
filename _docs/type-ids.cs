using Compze.TypeIdentifiers;

#pragma warning disable // Documentation example code: each region shows a type mapper, or types that a mapper maps or doesn't.
// ReSharper disable UnusedType.Global
// ReSharper disable UnusedMember.Global
// ReSharper disable UnusedTypeParameter

// ReSharper disable once CheckNamespace
namespace Compze.Documentation.TypeIdentifiers.TypeIds
{
   #region mapper
   class TypeIds : IAssemblyTypeMapper
   {
      public void Map(IAssemblyTypeMappingRegistrar map) => map
         .Map<IOrderTevent>("6f2b9a51-0c7d-4e3a-9b18-5d4e2f7a1c03")
         .Map<OrderPlaced>("d1e04b7c-83a2-4f69-a5c0-9e7b31f2d864")
         .MapOpenGeneric(typeof(Page<>), "3a8c5e90-17f4-4b2d-8e6a-c04d9b1f5a27")
         .ReadRetiredTypeAs<OrderPlaced>("b9047d3e-6a15-4c8f-92e1-7f3a0c5d8b46");
   }

   public interface IOrderTevent;
   public class OrderPlaced : IOrderTevent;
   public class Page<TItem>;
   #endregion
}

namespace Compze.Documentation.TypeIdentifiers.TypeIdsOfEveryTypeThatCanBeAValue
{
   #region CompzeTypeIdentifiers0001
   class TypeIds : IAssemblyTypeMapper
   {
      public void Map(IAssemblyTypeMappingRegistrar map) => map
         .Map<OrderPlaced>("d1e04b7c-83a2-4f69-a5c0-9e7b31f2d864");
   }

   public class OrderPlaced;
   public class OrderRefunded; // CompzeTypeIdentifiers0001: OrderRefunded can be a value, and has no type id.
   #endregion
}

namespace Compze.Documentation.TypeIdentifiers.ATypeMapperTheAnalyzerCanNotRead
{
   #region CompzeTypeIdentifiers0002
   class TypeIds : IAssemblyTypeMapper
   {
      public void Map(IAssemblyTypeMappingRegistrar map)
      {
         map.Map<OrderPlaced>("d1e04b7c-83a2-4f69-a5c0-9e7b31f2d864");
         MapTheRefunds(map); // CompzeTypeIdentifiers0002: the registrar goes on to code the analyzer doesn't read.
      }

      static void MapTheRefunds(IAssemblyTypeMappingRegistrar map) => map.Map<OrderRefunded>("0e5c7a92-4b31-4d8f-a6e2-1c9f3b7d5a80");
   }

   public class OrderPlaced;
   public class OrderRefunded;
   #endregion
}
