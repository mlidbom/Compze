using System.Text.Json;
using System.Text.Json.Nodes;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using JsonSerializer = Newtonsoft.Json.JsonSerializer;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>A <see cref="JsonObject"/> holds the JSON to store. Its keys, even <c>$type</c>, are data, and its values have no CLR type<br/>
/// for Compze to record. Writes it inline and reads it back as a JSON object.</summary>
sealed class WriteJsonObjectsInline : JsonConverter<JsonObject>, IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract.UnderlyingType == typeof(JsonObject)) contract.Converter = this;
   }

   public override void WriteJson(JsonWriter writer, JsonObject? value, JsonSerializer serializer) =>
      Write(writer, System.Text.Json.JsonSerializer.SerializeToElement(value));

   ///<summary>Lets <paramref name="writer"/> indent and escape the JSON in its enclosing document. A number is already JSON, and writing<br/>
   /// its text directly preserves its full precision and exponent.</summary>
   static void Write(JsonWriter writer, JsonElement value)
   {
      switch(value.ValueKind)
      {
         case JsonValueKind.Object:
            writer.WriteStartObject();
            foreach(var property in value.EnumerateObject())
            {
               writer.WritePropertyName(property.Name);
               Write(writer, property.Value);
            }
            writer.WriteEndObject();
            break;
         case JsonValueKind.Array:
            writer.WriteStartArray();
            foreach(var item in value.EnumerateArray()) Write(writer, item);
            writer.WriteEndArray();
            break;
         case JsonValueKind.String:
            writer.WriteValue(value.GetString());
            break;
         default:
            writer.WriteRawValue(value.GetRawText());
            break;
      }
   }

   public override JsonObject? ReadJson(JsonReader reader, Type objectType, JsonObject? existingValue, bool hasExistingValue, JsonSerializer serializer) =>
      reader.TokenType switch
      {
         JsonToken.Null => null,
         JsonToken.StartObject when reader is StoredJsonReader stored => stored.ReadJsonObject(),
         JsonToken.StartObject => JsonNode.Parse(JObject.Load(reader).ToString(Formatting.None))!.AsObject(),
         _ => throw new JsonSerializationException($"Expected a JSON object at '{reader.Path}', found {reader.TokenType}.")
      };
}
