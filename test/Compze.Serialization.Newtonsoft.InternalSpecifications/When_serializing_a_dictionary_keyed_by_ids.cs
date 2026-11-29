using Compze.Abstractions;
using Compze.Tests.Infrastructure.XUnit;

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
                                           "AnimalsByName": {
                                             "30000000-0000-0000-0000-000000000000": {
                                               "$type": "0b6f4c39-3e0e-4f3b-a5d6-7a9e0c4f6d21, 0",
                                               "Name": "Rex"
                                             }
                                           }
                                         }
                                         """;

   [PCTSerializer] public void each_key_is_written_as_the_value_it_wraps_and_each_value_keeps_its_type_name() =>
      Root.Create()
          ._(DocumentSerializer.Serialize)
          .Must()
          .Be(ExpectedSerializedData);

   [PCTSerializer] public void what_was_read_back_holds_what_was_written() =>
      DocumentSerializer.Deserialize<Root>(DocumentSerializer.Serialize(Root.Create()))
                        .Must()
                        .DeepEqual(Root.Create());

   internal class NameId(Guid value) : TentityId(value);

   class Root
   {
      internal static Root Create() => new()
                                       {
                                          NamesById = new Dictionary<NameId, string>
                                                      {
                                                         [new NameId(Guid.Parse("10000000-0000-0000-0000-000000000000"))] = "one",
                                                         [new NameId(Guid.Parse("20000000-0000-0000-0000-000000000000"))] = "two"
                                                      },
                                          AnimalsByName = new Dictionary<TaggregateId, When_serializing_collections_behind_their_interfaces.Animal>
                                                          {
                                                             [new TaggregateId(Guid.Parse("30000000-0000-0000-0000-000000000000"))] = new When_serializing_collections_behind_their_interfaces.Dog { Name = "Rex" }
                                                          }
                                       };

      public Dictionary<NameId, string> NamesById { get; set; } = new();
      public IReadOnlyDictionary<TaggregateId, When_serializing_collections_behind_their_interfaces.Animal> AnimalsByName { get; set; } = new Dictionary<TaggregateId, When_serializing_collections_behind_their_interfaces.Animal>();
   }
}
