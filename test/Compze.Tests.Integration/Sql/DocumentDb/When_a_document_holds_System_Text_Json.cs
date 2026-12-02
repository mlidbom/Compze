using System.Text.Json;
using System.Text.Json.Nodes;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using static Compze.Tests.Integration.Sql.DocumentDb.DocumentStoredByEitherSerializer;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_a_document_holds_System_Text_Json
{
   const string Date = "2030-01-02T03:04:05.000+01:00";
   static readonly int[] TwoNumbers = [1, 2];
   const string Number = "1.234567890123456789012345678901e+32";
   const string Array = $$$"""["{{{Date}}}",{{{Number}}},true,null]""";
   const string Object = $$$"""{"$type":"consumer data","items":{{{Array}}}}""";

   [PCTSerializer] public void both_serializers_read_its_JsonElement_with_the_stored_members() =>
      StoreAndRead(new Document { Element = JsonElement.Parse(Object) }, read => read.Element.GetProperty("$type").GetString().Must().Be("consumer data"));

   [PCTSerializer] public void both_serializers_read_its_JsonDocument_with_the_stored_number()
   {
      using var json = JsonDocument.Parse(Array);
      StoreAndRead(new Document { DocumentValue = json }, read =>
      {
         using var restored = read.DocumentValue!;
         restored.RootElement[1].GetRawText().Must().Be(Number);
      });
   }

   [PCTSerializer] public void both_serializers_read_its_JsonObject_with_the_stored_members() =>
      StoreAndRead(new Document { Object = JsonNode.Parse(Object)!.AsObject() }, read => read.Object!.ToJsonString().Must().Be(JsonNode.Parse(Object)!.ToJsonString()));

   [PCTSerializer] public void both_serializers_read_its_JsonArray_with_the_stored_items() =>
      StoreAndRead(new Document { Array = JsonNode.Parse(Array)!.AsArray() }, read => read.Array!.ToJsonString().Must().Be(JsonNode.Parse(Array)!.ToJsonString()));

   [PCTSerializer] public void both_serializers_read_its_JsonValue_with_the_stored_number() =>
      StoreAndRead(new Document { ScalarData = JsonNode.Parse(Number)!.AsValue() }, read => read.ScalarData!.ToJsonString().Must().Be(Number));

   [PCTSerializer] public void both_serializers_read_its_JsonNode_with_the_stored_date_string() =>
      StoreAndRead(new Document { Node = JsonValue.Create(Date) }, read => read.Node!.GetValue<string>().Must().Be(Date));

   [PCTSerializer] public void both_serializers_read_a_JsonValue_holding_NaN_as_the_JSON_string_NaN() =>
      StoreAndRead(new Document { ScalarData = JsonValue.Create(double.NaN) }, read => read.ScalarData!.GetValue<string>().Must().Be("NaN"));

   [PCTSerializer] public void both_serializers_read_a_JsonValue_holding_a_text_converted_id_as_the_converters_text() =>
      StoreAndRead(new Document { ScalarData = JsonValue.Create(new When_a_document_holds_a_type_converted_to_and_from_text.RowId("row/42")) },
                   read => read.ScalarData!.GetValue<string>().Must().Be("row/42"));

   [PCTSerializer] public void a_JsonValue_member_that_would_store_an_array_is_refused_when_writing_naming_the_member() =>
      Invoking(() => Store(new Document { ScalarData = JsonValue.Create(TwoNumbers) })).Must().Throw<Exception>().Which.Message
         .Must().Contain("JsonNode").Contain("ScalarData");

   [PCTSerializer] public void a_JsonNode_member_can_hold_a_CLR_array_and_reads_back_as_a_JSON_array() =>
      StoreAndRead(new Document { Node = JsonValue.Create(TwoNumbers) }, read => read.Node!.AsArray().ToJsonString().Must().Be("[1,2]"));

   [PCTSerializer] public void both_serializers_read_a_JsonValue_holding_an_integer_beyond_CLR_numeric_limits()
   {
      var integer = new string('9', 400);
      StoreAndRead(new Document { ScalarData = JsonNode.Parse(integer)!.AsValue() }, read => read.ScalarData!.ToJsonString().Must().Be(integer));
   }

   [PCTSerializer] public void both_serializers_read_consecutive_JsonElements_with_their_stored_scalar_values()
   {
      string[] values = ["null", "true", "-0.0123400e-5", "\"comma, quote\\\"\"", "false"];
      var elements = values.Select(it => JsonElement.Parse(it)).ToArray();
      StoreAndRead(new Document { Elements = elements }, read => read.Elements.Select(it => it.GetRawText()).Must().SequenceEqual(values));
   }

   internal sealed class Document
   {
      public JsonElement Element { get; set; } = JsonElement.Parse("null");
      public JsonElement[] Elements { get; set; } = [];
      public JsonDocument? DocumentValue { get; set; }
      public JsonObject? Object { get; set; }
      public JsonArray? Array { get; set; }
      public JsonValue? ScalarData { get; set; }
      public JsonNode? Node { get; set; }
   }
}
