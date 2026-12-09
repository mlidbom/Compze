using Compze.TypeIdentifiers;

[assembly: AssemblyTypeMapper(typeof(Compze.Serialization.SystemTextJson.InternalSpecifications.AssemblyTypeMapper))]

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class AssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
   {
      map.Map<TeventStoreTeventSerializerTests.TestTevent>("60c5ec86-b6e5-45e2-828e-8c912b1d1090")
         .Map<OriginalTypes.TypeA>("645544b7-e56c-4e3c-81cd-149e9be90bd7")
         .Map<OriginalTypes.TypeB>("acd2c07a-d3d1-4217-9e71-b13c2775e86d")
         .Map<OriginalTypes.TypeA.TypeAA>("f583784b-29d2-499b-a205-59ea6ef57cb3")
         .Map<OriginalTypes.TypeB.TypeBB>("d65a7c6a-eeb5-485a-a86a-cd4ac8ca99cf")
         .Map<When_serializing_types_with_EntityId_members.User>("fc967965-cab8-466c-b090-b0d9b3555708")
         .Map<When_serializing_collections_behind_their_interfaces.Dog>("0b6f4c39-3e0e-4f3b-a5d6-7a9e0c4f6d21")
         .Map<When_serializing_collections_behind_their_interfaces.Animal>("cd2f6750-492c-4824-8a09-09b44c01ca7a")
         .Map<OriginalTypes.IHoldsATypeName>("922f9d0e-69ba-482b-ad1d-da4b8a2bf424")
         .Map<When_serializing_values_behind_an_interface_that_arent_written_as_objects.Pack>("46c0a264-ef13-4def-927c-95994eef52f7")
         .Map<When_serializing_values_behind_an_interface_that_arent_written_as_objects.Quantity>("99f495c9-ce25-4af4-83c8-af5058bc4c1e")
         .Map<When_two_containers_declare_type_mappings.Parcel>(When_two_containers_declare_type_mappings.Parcel.Guid);
   }
}
