using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;
using static Compze.Must.MustActions;
using Dog = Compze.Serialization.Newtonsoft.InternalSpecifications.When_serializing_collections_behind_their_interfaces.Dog;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>A value behind a member declared as <see cref="object"/> is written with its <c>$type</c>, as behind an interface, and read back as its<br/>
/// own type. A value written as a single value, such as a number or a text, has no room for a <c>$type</c>, so it is refused when written.</summary>
public class When_serializing_values_behind_a_member_declared_as_object : SerializerTest
{
   const string ADogAsWritten = """
                                {
                                  "Thing": {
                                    "$type": "0b6f4c39-3e0e-4f3b-a5d6-7a9e0c4f6d21, 0",
                                    "Name": "Rex"
                                  }
                                }
                                """;

   [PCTSerializer] public void an_object_is_written_with_its_type_id() =>
      DocumentSerializer.Serialize(new HoldsAThing { Thing = new Dog { Name = "Rex" } }).Must().Be(ADogAsWritten);

   [PCTSerializer] public void an_object_reads_back_as_its_own_type() =>
      DocumentSerializer.Deserialize<HoldsAThing>(ADogAsWritten).Thing.Must().Satisfy(it => it is Dog { Name: "Rex" });

   [PCTSerializer] public void a_collection_reads_back_as_its_own_type_with_its_items() =>
      DocumentSerializer.Deserialize<HoldsAThing>(DocumentSerializer.Serialize(new HoldsAThing { Thing = new List<Dog> { new() { Name = "Rex" } } }))
                        .Thing.Must().Satisfy(it => it is List<Dog> and [{ Name: "Rex" }]);

   [PCTSerializer] public void a_number_is_refused_when_written_saying_why() =>
      Invoking(() => DocumentSerializer.Serialize(new HoldsAThing { Thing = 3 })).Must().Throw<Exception>()
                                                                                  .Which.ToString().Must().Contain("A System.Int32 can't be written where a System.Object is declared: it is written as a single value");

   [PCTSerializer] public void a_text_is_refused_when_written_saying_why() =>
      Invoking(() => DocumentSerializer.Serialize(new HoldsAThing { Thing = "three" })).Must().Throw<Exception>()
                                                                                        .Which.ToString().Must().Contain("A System.String can't be written where a System.Object is declared");

   [PCTSerializer] public void in_a_dictionary_a_number_is_refused_when_written_saying_why() =>
      Invoking(() => DocumentSerializer.Serialize(new HoldsThings { Things = new Dictionary<string, object> { ["count"] = 3 } })).Must().Throw<Exception>()
                                                                                                                                 .Which.ToString().Must().Contain("A System.Int32 can't be written where a System.Object is declared");

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class HoldsAThing
   {
      public object? Thing { get; set; }
   }

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] public class HoldsThings
   {
      public IReadOnlyDictionary<string, object> Things { get; init; } = new Dictionary<string, object>();
   }
}
