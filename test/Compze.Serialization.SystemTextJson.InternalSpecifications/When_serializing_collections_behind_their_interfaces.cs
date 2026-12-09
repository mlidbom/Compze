

// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable MemberCanBePrivate.Global

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

public class When_serializing_collections_behind_their_interfaces : SerializerTest
{
   static readonly string ExpectedSerializedData = """
                                         {
                                           "FromACollectionExpression": [
                                             1,
                                             2
                                           ],
                                           "AList": [
                                             3
                                           ],
                                           "ASet": [
                                             4
                                           ],
                                           "ADictionary": {
                                             "five": 5
                                           },
                                           "Animals": [
                                             {
                                               "$type": "0b6f4c39-3e0e-4f3b-a5d6-7a9e0c4f6d21, 0",
                                               "Name": "Rex"
                                             }
                                           ],
                                           "ListsOfAnimals": [
                                             [
                                               {
                                                 "$type": "0b6f4c39-3e0e-4f3b-a5d6-7a9e0c4f6d21, 0",
                                                 "Name": "Fido"
                                               }
                                             ]
                                           ]
                                         }
                                         """.ReplaceLineEndings();

   [XF] public void each_collection_is_written_with_no_type_id_and_its_items_of_a_derived_type_with_theirs() =>
      Root.Create()
          ._(DocumentSerializer.Serialize)
          .Must()
          .Be(ExpectedSerializedData);

   [XF] public void serializing_what_was_read_back_gives_the_same_text() =>
      Root.Create()
          ._(DocumentSerializer.Serialize)
          ._(DocumentSerializer.Deserialize<Root>)
          ._(DocumentSerializer.Serialize)
          .Must()
          .Be(ExpectedSerializedData);

   [XF] public void what_was_read_back_holds_what_was_written()
   {
      var roundTripped = DocumentSerializer.Deserialize<Root>(DocumentSerializer.Serialize(Root.Create()));

      roundTripped.FromACollectionExpression.Must().SequenceEqual([1, 2]);
      roundTripped.AList.Must().SequenceEqual([3]);
      roundTripped.ASet.Must().SequenceEqual([4]);
      roundTripped.ADictionary["five"].Must().Be(5);
      roundTripped.Animals.Single().Must().BeExactType<Dog>();
      roundTripped.ListsOfAnimals.Single().Single().Must().BeExactType<Dog>();
   }

   internal class Animal
   {
      public string Name { get; set; } = "";
   }

   internal class Dog : Animal;

   class Root
   {
      internal static Root Create()
      {
         var numbers = new List<int> { 1, 2 };
         return new()
                {
                   FromACollectionExpression = [..numbers],
                   AList = new List<int> { 3 },
                   ASet = new HashSet<int> { 4 },
                   ADictionary = new Dictionary<string, int> { ["five"] = 5 },
                   Animals = [new Dog { Name = "Rex" }],
                   ListsOfAnimals = [new List<Animal> { new Dog { Name = "Fido" } }]
                };
      }

      public IReadOnlyList<int> FromACollectionExpression { get; set; } = [];
      public IList<int> AList { get; set; } = [];
      public IReadOnlySet<int> ASet { get; set; } = new HashSet<int>();
      public IReadOnlyDictionary<string, int> ADictionary { get; set; } = new Dictionary<string, int>();
      public IReadOnlyList<Animal> Animals { get; set; } = [];
      public IReadOnlyList<IReadOnlyList<Animal>> ListsOfAnimals { get; set; } = [];
   }
}
