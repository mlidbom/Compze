using System.Text.Json;
using Compze.Must;
using Compze.xUnitBDD;

#pragma warning disable CA1052 //I should make an inherited class static? Really?

namespace Compze.Abstractions.Specifications.IdTypes;

public class Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
{
   static readonly JsonSerializerOptions Options = new();

   static readonly Guid GuidValue = Guid.Parse("10000000-0000-0000-0000-000000000000");

   public class an_object_holding_an_EntityId : Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
   {
      readonly HoldingAnEntityId _original = new(new EntityId(GuidValue));
      readonly string _json;

      public an_object_holding_an_EntityId() => _json = JsonSerializer.Serialize(_original, Options);

      [XF] public void is_written_with_the_id_as_the_string_of_its_guid() =>
         _json.Must().Be("""{"EntityId":"10000000-0000-0000-0000-000000000000"}""");

      public class and_read_back : an_object_holding_an_EntityId
      {
         readonly HoldingAnEntityId _readBack;

         public and_read_back() => _readBack = JsonSerializer.Deserialize<HoldingAnEntityId>(_json, Options)!;

         [XF] public void holds_the_EntityId_it_was_written_with() => _readBack.EntityId.Must().Be(_original.EntityId);
      }
   }

   public class a_dictionary_keyed_by_an_EntityId : Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
   {
      readonly Dictionary<EntityId, string> _original = new() { [new EntityId(GuidValue)] = "taberu" };
      readonly string _json;

      public a_dictionary_keyed_by_an_EntityId() => _json = JsonSerializer.Serialize(_original, Options);

      [XF] public void is_written_with_the_key_as_the_string_of_its_guid() =>
         _json.Must().Be("""{"10000000-0000-0000-0000-000000000000":"taberu"}""");

      public class and_read_back : a_dictionary_keyed_by_an_EntityId
      {
         readonly Dictionary<EntityId, string> _readBack;

         public and_read_back() => _readBack = JsonSerializer.Deserialize<Dictionary<EntityId, string>>(_json, Options)!;

         [XF] public void holds_the_key_and_the_value_it_was_written_with() => _readBack.Single().Must().Be(_original.Single());
      }
   }

   class HoldingAnEntityId(EntityId entityId)
   {
      public EntityId EntityId { get; } = entityId;
   }
}
