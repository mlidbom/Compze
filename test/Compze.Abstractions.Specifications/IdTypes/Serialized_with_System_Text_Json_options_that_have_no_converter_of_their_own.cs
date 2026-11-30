using System.Text.Json;
using Compze.Must;
using Compze.Tessaging;
using Compze.xUnitBDD;

#pragma warning disable CA1052 //I should make an inherited class static? Really?

namespace Compze.Abstractions.Specifications.IdTypes;

public class Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
{
   static readonly JsonSerializerOptions Options = new();

   static readonly Guid FirstGuid = Guid.Parse("10000000-0000-0000-0000-000000000000");
   static readonly Guid SecondGuid = Guid.Parse("20000000-0000-0000-0000-000000000000");

   public class an_object_holding_an_EntityId_and_a_TessageId : Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
   {
      readonly HoldingAnEntityIdAndATessageId _original = new(new EntityId(FirstGuid), new TessageId(SecondGuid));
      readonly string _json;

      public an_object_holding_an_EntityId_and_a_TessageId() => _json = JsonSerializer.Serialize(_original, Options);

      [XF] public void is_written_with_each_id_as_the_string_of_its_guid() =>
         _json.Must().Be("""{"EntityId":"10000000-0000-0000-0000-000000000000","TessageId":"20000000-0000-0000-0000-000000000000"}""");

      public class and_read_back : an_object_holding_an_EntityId_and_a_TessageId
      {
         readonly HoldingAnEntityIdAndATessageId _readBack;

         public and_read_back() => _readBack = JsonSerializer.Deserialize<HoldingAnEntityIdAndATessageId>(_json, Options)!;

         [XF] public void holds_the_EntityId_it_was_written_with() => _readBack.EntityId.Must().Be(_original.EntityId);
         [XF] public void holds_the_TessageId_it_was_written_with() => _readBack.TessageId.Must().Be(_original.TessageId);
      }
   }

   public class dictionaries_keyed_by_an_EntityId_and_by_a_TessageId : Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
   {
      readonly KeyedByIds _original = new(new Dictionary<EntityId, string> { [new EntityId(FirstGuid)] = "taberu" },
                                          new Dictionary<TessageId, string> { [new TessageId(SecondGuid)] = "nomu" });
      readonly string _json;

      public dictionaries_keyed_by_an_EntityId_and_by_a_TessageId() => _json = JsonSerializer.Serialize(_original, Options);

      [XF] public void are_written_with_each_key_as_the_string_of_its_guid() =>
         _json.Must().Be("""{"ByEntityId":{"10000000-0000-0000-0000-000000000000":"taberu"},"ByTessageId":{"20000000-0000-0000-0000-000000000000":"nomu"}}""");

      public class and_read_back : dictionaries_keyed_by_an_EntityId_and_by_a_TessageId
      {
         readonly KeyedByIds _readBack;

         public and_read_back() => _readBack = JsonSerializer.Deserialize<KeyedByIds>(_json, Options)!;

         [XF] public void hold_the_keys_and_values_they_were_written_with() =>
            new { _readBack.ByEntityId, _readBack.ByTessageId }
              .Must().Satisfy(it => it.ByEntityId.Keys.Single() == _original.ByEntityId.Keys.Single() && it.ByEntityId.Values.Single() == "taberu"
                                 && it.ByTessageId.Keys.Single() == _original.ByTessageId.Keys.Single() && it.ByTessageId.Values.Single() == "nomu");
      }
   }

   class HoldingAnEntityIdAndATessageId(EntityId entityId, TessageId tessageId)
   {
      public EntityId EntityId { get; } = entityId;
      public TessageId TessageId { get; } = tessageId;
   }

   class KeyedByIds(Dictionary<EntityId, string> byEntityId, Dictionary<TessageId, string> byTessageId)
   {
      public Dictionary<EntityId, string> ByEntityId { get; } = byEntityId;
      public Dictionary<TessageId, string> ByTessageId { get; } = byTessageId;
   }
}
