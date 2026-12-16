using JetBrains.Annotations;
using static Compze.Must.MustActions;
using Dog = Compze.Serialization.SystemTextJson.InternalSpecifications.When_serializing_collections_behind_their_interfaces.Dog;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

///<summary>The list the compiler makes for a collection expression, such as <c>IReadOnlyList&lt;Dog&gt; Dogs = [rex, fido]</c>, is written as it<br/>
/// is, with no <c>$type</c>, and read back as the <see cref="List{T}"/> of its items, the type the interface is read back as: so its item type<br/>
/// needs no mapping.</summary>
public class When_serializing_a_collection_expression_behind_an_interface : SerializerTest
{
   const string AnEmptyCollectionOfBytes = """
                                           {
                                             "Bytes": ""
                                           }
                                           """;

   [XF] public void an_empty_collection_of_bytes_is_written_as_the_empty_string() =>
      DocumentSerializer.Serialize(new HoldsBytes { Bytes = [] }).Must().Be(AnEmptyCollectionOfBytes);

   [XF] public void the_stored_empty_string_reads_back_as_an_empty_list_of_bytes() =>
      DocumentSerializer.Deserialize<HoldsBytes>(AnEmptyCollectionOfBytes).Bytes.Must().Satisfy(it => it is List<byte> and []);

   [XF] public void a_non_empty_Base64_string_is_still_refused() =>
      Invoking(() => DocumentSerializer.Deserialize<HoldsBytes>("""{"Bytes":"AP8="}"""))
        .Must().Throw<Exception>().Which.Message.Must().Contain("$type");

   sealed class HoldsBytes
   {
      public required IReadOnlyList<byte> Bytes { get; init; }
   }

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
