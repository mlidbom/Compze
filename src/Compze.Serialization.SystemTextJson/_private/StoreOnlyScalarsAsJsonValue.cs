using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>A <see cref="JsonValue"/> can hold a CLR value that serializes as an object or array, but only a JSON scalar can be
/// read back as a <see cref="JsonValue"/>. Refuse the write at its member while a <see cref="JsonNode"/> can still hold any shape.</summary>
sealed class StoreOnlyScalarsAsJsonValue : JsonConverter<JsonValue>
{
   static readonly JsonConverter<JsonValue> Native = (JsonConverter<JsonValue>)JsonSerializerOptions.Default.GetConverter(typeof(JsonValue));

   public override JsonValue? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
      Native.Read(ref reader, typeToConvert, options);

   public override void Write(Utf8JsonWriter writer, JsonValue value, JsonSerializerOptions options)
   {
      var json = JsonSerializer.SerializeToElement<JsonNode>(value, options);
      if(json.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
         throw new NotSupportedException($"Cannot store {json.ValueKind} as a JsonValue. Declare it as JsonNode to read it back.");
      json.WriteTo(writer);
   }
}
