using JetBrains.Annotations;
using Dog = Compze.Serialization.SystemTextJson.InternalSpecifications.When_serializing_collections_behind_their_interfaces.Dog;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

///<summary>The list the compiler makes for a collection expression, such as <c>IReadOnlyList&lt;Dog&gt; Dogs = [rex, fido]</c>, is written as it<br/>
/// is, with no <c>$type</c>, and read back as the <see cref="List{T}"/> of its items, the type the interface is read back as: so its item type<br/>
/// needs no mapping.</summary>
public class When_serializing_a_collection_expression_behind_an_interface : SerializerTest
{
   [XF] public void of_a_mapped_item_type_it_reads_back_as_a_list_of_its_items() =>
      DocumentSerializer.Deserialize<HoldsDogs>(DocumentSerializer.Serialize(new HoldsDogs { Dogs = [new Dog { Name = "Rex" }, new Dog { Name = "Fido" }] }))
                        .Dogs.Must().Satisfy(it => it is List<Dog> and [{ Name: "Rex" }, { Name: "Fido" }]);

   [XF] public void of_an_item_type_that_is_not_mapped_it_reads_back_as_a_list_of_its_items() =>
      DocumentSerializer.Deserialize<HoldsParts>(DocumentSerializer.Serialize(new HoldsParts { Parts = [new UnmappedPart { Name = "a wheel" }] }))
                        .Parts.Must().Satisfy(it => it is List<UnmappedPart> and [{ Name: "a wheel" }]);

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] internal class HoldsDogs
   {
      public IReadOnlyList<Dog> Dogs { get; init; } = [];
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class UnmappedPart
   {
      public string Name { get; init; } = "";
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class HoldsParts
   {
      public IReadOnlyList<UnmappedPart> Parts { get; init; } = [];
   }
}
