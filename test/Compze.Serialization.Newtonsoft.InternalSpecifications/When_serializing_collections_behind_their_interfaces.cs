using Compze.Tests.Infrastructure.XUnit;

// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable MemberCanBePrivate.Global

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

public class When_serializing_collections_behind_their_interfaces : SerializerTest
{
   const string ExpectedSerializedData = """
                                         {
                                           "FromACollectionExpression": {
                                             "$type": "System.Collections.Generic.List`1[[System.Int32, System.Private.CoreLib]], System.Private.CoreLib",
                                             "$values": [
                                               1,
                                               2
                                             ]
                                           },
                                           "AList": {
                                             "$type": "System.Collections.Generic.List`1[[System.Int32, System.Private.CoreLib]], System.Private.CoreLib",
                                             "$values": [
                                               3
                                             ]
                                           },
                                           "ASet": {
                                             "$type": "System.Collections.Generic.HashSet`1[[System.Int32, System.Private.CoreLib]], System.Private.CoreLib",
                                             "$values": [
                                               4
                                             ]
                                           },
                                           "ADictionary": {
                                             "$type": "System.Collections.Generic.Dictionary`2[[System.String, System.Private.CoreLib],[System.Int32, System.Private.CoreLib]], System.Private.CoreLib",
                                             "five": 5
                                           },
                                           "Animals": {
                                             "$type": "System.Collections.Generic.List`1[[cd2f6750-492c-4824-8a09-09b44c01ca7a, 0]], System.Private.CoreLib",
                                             "$values": [
                                               {
                                                 "$type": "0b6f4c39-3e0e-4f3b-a5d6-7a9e0c4f6d21, 0",
                                                 "Name": "Rex"
                                               }
                                             ]
                                           },
                                           "ListsOfAnimals": {
                                             "$type": "System.Collections.Generic.List`1[[System.Collections.Generic.IReadOnlyList`1[[cd2f6750-492c-4824-8a09-09b44c01ca7a, 0]], System.Private.CoreLib]], System.Private.CoreLib",
                                             "$values": [
                                               {
                                                 "$type": "System.Collections.Generic.List`1[[cd2f6750-492c-4824-8a09-09b44c01ca7a, 0]], System.Private.CoreLib",
                                                 "$values": [
                                                   {
                                                     "$type": "0b6f4c39-3e0e-4f3b-a5d6-7a9e0c4f6d21, 0",
                                                     "Name": "Fido"
                                                   }
                                                 ]
                                               }
                                             ]
                                           }
                                         }
                                         """;

   [PCTSerializer] public void each_collection_is_written_with_its_type_id_and_its_items_with_theirs() =>
      Root.Create()
          ._(DocumentSerializer.Serialize)
          .Must()
          .Be(ExpectedSerializedData);

   [PCTSerializer] public void serializing_what_was_read_back_gives_the_same_text() =>
      Root.Create()
          ._(DocumentSerializer.Serialize)
          ._(DocumentSerializer.Deserialize<Root>)
          ._(DocumentSerializer.Serialize)
          .Must()
          .Be(ExpectedSerializedData);

   [PCTSerializer] public void what_was_read_back_holds_what_was_written()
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
