using System.Text.Json.Nodes;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

public class When_serializing_a_JsonObject : SerializerTest
{
   const string Stored = """
                         {
                           "Data": {
                             "$type": "consumer data",
                             "nested": [
                               {
                                 "when": "2030-01-02T03:04:05.000+01:00",
                                 "number": 1.234567890123456789012345678901e+32
                               },
                               true,
                               null
                             ]
                           }
                         }
                         """;

   const string WithNull = """
                           {
                             "Data": null
                           }
                           """;

   static JsonObject Data() =>
      JsonNode.Parse("""{"$type":"consumer data","nested":[{"when":"2030-01-02T03:04:05.000+01:00","number":1.234567890123456789012345678901e+32},true,null]}""")!.AsObject();

   [PCTSerializer] public void its_keys_and_nested_arrays_and_objects_are_written_inline() =>
      DocumentSerializer.Serialize(new HoldsJson(Data())).Must().Be(Stored);

   [PCTSerializer] public void its_keys_strings_and_numbers_are_read_back_as_stored() =>
      DocumentSerializer.Deserialize<HoldsJson>(Stored).Data!.ToJsonString().Must().Be(Data().ToJsonString());

   [PCTSerializer] public void null_is_written_as_json_null() =>
      DocumentSerializer.Serialize(new HoldsJson(null)).Must().Be(WithNull);

   [PCTSerializer] public void json_null_is_read_back_as_null() =>
      DocumentSerializer.Deserialize<HoldsJson>(WithNull).Data.Must().BeNull();

   [PCTSerializer] public void an_integer_too_large_for_a_CLR_number_is_kept_as_stored()
   {
      var number = new string('9', 400);
      var stored = $$$"""{"Data":{"numbers":[1,{{{number}}}]}}""";
      DocumentSerializer.Deserialize<HoldsJson>(stored).Data!["numbers"]![1]!.ToJsonString().Must().Be(number);
   }

   class HoldsJson(JsonObject? data)
   {
      public JsonObject? Data { get; } = data;
   }
}
