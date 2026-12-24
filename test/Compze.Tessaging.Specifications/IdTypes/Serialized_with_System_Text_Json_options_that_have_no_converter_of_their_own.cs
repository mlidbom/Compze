using System.Text.Json;
using Compze.Must;
using Compze.xUnitBDD;

#pragma warning disable CA1052 //I should make an inherited class static? Really?

namespace Compze.Tessaging.Specifications.IdTypes;

public class Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
{
   static readonly JsonSerializerOptions Options = new();

   static readonly Guid GuidValue = Guid.Parse("10000000-0000-0000-0000-000000000000");

   public class an_object_holding_a_TessageId : Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
   {
      readonly HoldingATessageId _original = new(new TessageId(GuidValue));
      readonly string _json;

      public an_object_holding_a_TessageId() => _json = JsonSerializer.Serialize(_original, Options);

      [XF] public void is_written_with_the_id_as_the_string_of_its_guid() =>
         _json.Must().Be("""{"TessageId":"10000000-0000-0000-0000-000000000000"}""");

      public class and_read_back : an_object_holding_a_TessageId
      {
         readonly HoldingATessageId _readBack;

         public and_read_back() => _readBack = JsonSerializer.Deserialize<HoldingATessageId>(_json, Options)!;

         [XF] public void holds_the_TessageId_it_was_written_with() => _readBack.TessageId.Must().Be(_original.TessageId);
      }
   }

   public class a_dictionary_keyed_by_a_TessageId : Serialized_with_System_Text_Json_options_that_have_no_converter_of_their_own
   {
      readonly Dictionary<TessageId, string> _original = new() { [new TessageId(GuidValue)] = "taberu" };
      readonly string _json;

      public a_dictionary_keyed_by_a_TessageId() => _json = JsonSerializer.Serialize(_original, Options);

      [XF] public void is_written_with_the_key_as_the_string_of_its_guid() =>
         _json.Must().Be("""{"10000000-0000-0000-0000-000000000000":"taberu"}""");

      public class and_read_back : a_dictionary_keyed_by_a_TessageId
      {
         readonly Dictionary<TessageId, string> _readBack;

         public and_read_back() => _readBack = JsonSerializer.Deserialize<Dictionary<TessageId, string>>(_json, Options)!;

         [XF] public void holds_the_key_and_the_value_it_was_written_with() => _readBack.Single().Must().Be(_original.Single());
      }
   }

   class HoldingATessageId(TessageId tessageId)
   {
      public TessageId TessageId { get; } = tessageId;
   }
}
