using System.Text.Json;
using System.Text.Json.Nodes;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tests.Integration.Sql.DocumentDb.DocumentStoredByEitherSerializer;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_a_document_holds_System_Text_Json
{
   const string Date = "2030-01-02T03:04:05.000+01:00";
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
      StoreAndRead(new Document { Value = JsonNode.Parse(Number)!.AsValue() }, read => read.Value!.ToJsonString().Must().Be(Number));

   [PCTSerializer] public void both_serializers_read_its_JsonNode_with_the_stored_date_string() =>
      StoreAndRead(new Document { Node = JsonValue.Create(Date) }, read => read.Node!.GetValue<string>().Must().Be(Date));

   [PCTSerializer] public void both_serializers_read_a_JsonValue_holding_an_integer_beyond_CLR_numeric_limits()
   {
      var integer = new string('9', 400);
      StoreAndRead(new Document { Value = JsonNode.Parse(integer)!.AsValue() }, read => read.Value!.ToJsonString().Must().Be(integer));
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
      public JsonValue? Value { get; set; }
      public JsonNode? Node { get; set; }
   }
}
