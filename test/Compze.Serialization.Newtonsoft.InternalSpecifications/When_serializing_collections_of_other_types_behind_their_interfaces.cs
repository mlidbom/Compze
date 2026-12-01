using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;
using Pack = Compze.Serialization.Newtonsoft.InternalSpecifications.When_serializing_values_behind_an_interface_that_arent_written_as_objects.Pack;
using Dog = Compze.Serialization.Newtonsoft.InternalSpecifications.When_serializing_collections_behind_their_interfaces.Dog;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>A collection behind one of the BCL's collection interfaces that is of another type than the list, set or dictionary the interface<br/>
/// is read back as is written with its <c>$type</c>, and read back as its own type: nothing about its type is lost.</summary>
public class When_serializing_collections_of_other_types_behind_their_interfaces : SerializerTest
{
   const string ExpectedSerializedData = """
                                         {
                                           "AnArray": {
                                             "$type": "System.Int32[], System.Private.CoreLib",
                                             "$values": [
                                               1,
                                               2
                                             ]
                                           },
                                           "ASortedSet": {
                                             "$type": "System.Collections.Generic.SortedSet`1[[System.Int32, System.Private.CoreLib]], System.Collections",
                                             "$values": [
                                               3,
                                               4
                                             ]
                                           },
                                           "ASortedDictionary": {
                                             "$type": "System.Collections.Generic.SortedDictionary`2[[System.String, System.Private.CoreLib],[System.Int32, System.Private.CoreLib]], System.Collections",
                                             "five": 5
                                           },
                                           "ACollectionOfItsOwn": {
                                             "$type": "46c0a264-ef13-4def-927c-95994eef52f7, 0",
                                             "$values": [
                                               {
                                                 "Name": "Rex"
                                               }
                                             ]
                                           }
                                         }
                                         """;

   [PCTSerializer] public void each_is_written_with_its_type_id_beside_its_items() =>
      DocumentSerializer.Serialize(Root.Create()).Must().Be(ExpectedSerializedData);

   [PCTSerializer] public void each_reads_back_as_its_own_type() =>
      DocumentSerializer.Deserialize<Root>(DocumentSerializer.Serialize(Root.Create()))
                        .Must()
                        .Satisfy(it => it.AnArray is int[] and [1, 2]
                                    && it.ASortedSet is SortedSet<int> { Count: 2 }
                                    && it.ASortedDictionary is SortedDictionary<string, int> { Count: 1 }
                                    && it.ACollectionOfItsOwn is Pack and [{ Name: "Rex" }]);

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] class Root
   {
      internal static Root Create() => new()
                                       {
                                          AnArray = new[] { 1, 2 },
                                          ASortedSet = new SortedSet<int> { 4, 3 },
                                          ASortedDictionary = new SortedDictionary<string, int> { ["five"] = 5 },
                                          ACollectionOfItsOwn = new Pack { new() { Name = "Rex" } }
                                       };

      public IReadOnlyList<int> AnArray { get; set; } = [];
      public IReadOnlySet<int> ASortedSet { get; set; } = new HashSet<int>();
      public IReadOnlyDictionary<string, int> ASortedDictionary { get; set; } = new Dictionary<string, int>();
      public IReadOnlyList<Dog> ACollectionOfItsOwn { get; set; } = [];
   }
}
