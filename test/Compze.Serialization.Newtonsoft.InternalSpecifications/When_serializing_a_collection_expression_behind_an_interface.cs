using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;
using static Compze.Must.MustActions;
using Dog = Compze.Serialization.Newtonsoft.InternalSpecifications.When_serializing_collections_behind_their_interfaces.Dog;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>The list the compiler makes for a collection expression, such as <c>IReadOnlyList&lt;Dog&gt; Dogs = [rex, fido]</c>, is written as the<br/>
/// <see cref="List{T}"/> of its items, with that list's <c>$type</c>, which needs the item type mapped, as any <see cref="List{T}"/>'s does.</summary>
public class When_serializing_a_collection_expression_behind_an_interface : SerializerTest
{
   [PCTSerializer] public void of_a_mapped_item_type_it_reads_back_as_a_list_of_its_items() =>
      DocumentSerializer.Deserialize<HoldsDogs>(DocumentSerializer.Serialize(new HoldsDogs { Dogs = [new Dog { Name = "Rex" }, new Dog { Name = "Fido" }] }))
                        .Dogs.Must().Satisfy(it => it is List<Dog> and [{ Name: "Rex" }, { Name: "Fido" }]);

   [PCTSerializer] public void of_an_item_type_that_is_not_mapped_it_is_refused_when_written_naming_the_item_type() =>
      Invoking(() => DocumentSerializer.Serialize(new HoldsParts { Parts = [new UnmappedPart { Name = "a wheel" }] })).Must().Throw<Exception>()
                                                                                                                   .Which.ToString().Must().Contain("UnmappedPart");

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
