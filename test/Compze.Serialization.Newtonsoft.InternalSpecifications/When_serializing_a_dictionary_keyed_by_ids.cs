using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;

// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable MemberCanBePrivate.Global

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

public class When_serializing_a_dictionary_keyed_by_ids : SerializerTest
{
   const string ExpectedSerializedData = """
                                         {
                                           "NamesById": {
                                             "10000000-0000-0000-0000-000000000000": "one",
                                             "20000000-0000-0000-0000-000000000000": "two"
                                           },
                                           "AnimalsByTessage": {
                                             "$type": "System.Collections.Generic.Dictionary`2[[0469d68b-776e-4844-8766-1cec0a563e9c, 0],[cd2f6750-492c-4824-8a09-09b44c01ca7a, 0]], System.Private.CoreLib",
                                             "30000000-0000-0000-0000-000000000000": {
                                               "$type": "0b6f4c39-3e0e-4f3b-a5d6-7a9e0c4f6d21, 0",
                                               "Name": "Rex"
                                             }
                                           }
                                         }
                                         """;

   [PCTSerializer] public void each_key_is_written_as_the_guid_it_holds_and_each_value_keeps_its_type_name() =>
      Root.Create()
          ._(DocumentSerializer.Serialize)
          .Must()
          .Be(ExpectedSerializedData);

   [PCTSerializer] public void what_was_read_back_holds_what_was_written() =>
      DocumentSerializer.Deserialize<Root>(DocumentSerializer.Serialize(Root.Create()))
                        .Must()
                        .DeepEqual(Root.Create());

   [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] class Root
   {
      internal static Root Create() => new()
                                       {
                                          NamesById = new Dictionary<EntityId, string>
                                                      {
                                                         [new EntityId(Guid.Parse("10000000-0000-0000-0000-000000000000"))] = "one",
                                                         [new EntityId(Guid.Parse("20000000-0000-0000-0000-000000000000"))] = "two"
                                                      },
                                          AnimalsByTessage = new Dictionary<TessageId, When_serializing_collections_behind_their_interfaces.Animal>
                                                             {
                                                                [new TessageId(Guid.Parse("30000000-0000-0000-0000-000000000000"))] = new When_serializing_collections_behind_their_interfaces.Dog { Name = "Rex" }
                                                             }
                                       };

      public Dictionary<EntityId, string> NamesById { get; set; } = new();
      public IReadOnlyDictionary<TessageId, When_serializing_collections_behind_their_interfaces.Animal> AnimalsByTessage { get; set; } = new Dictionary<TessageId, When_serializing_collections_behind_their_interfaces.Animal>();
   }
}
