using System.Text.Json;
using System.Text.Json.Nodes;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using JsonSerializer = Newtonsoft.Json.JsonSerializer;
using SystemTextJsonSerializer = System.Text.Json.JsonSerializer;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>A <see cref="JsonElement"/>, <see cref="JsonDocument"/> or <see cref="JsonNode"/> holds the JSON to store.
/// Even a key spelled <c>$type</c> is part of that JSON.</summary>
sealed class WriteSystemTextJsonInline : JsonConverter, IJsonContractModifier
{
   public override bool CanConvert(Type objectType) =>
      objectType == typeof(JsonElement) || objectType == typeof(JsonElement?) || objectType == typeof(JsonDocument) || typeof(JsonNode).IsAssignableFrom(objectType);

   public void ModifyContract(JsonContract contract)
   {
      if(CanConvert(contract.UnderlyingType)) contract.Converter = this;
   }

   public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
   {
      switch(value)
      {
         case JsonElement element: Write(writer, element); break;
         case JsonDocument document: Write(writer, document.RootElement); break;
         case JsonNode node: Write(writer, SystemTextJsonSerializer.SerializeToElement(node)); break;
         default: writer.WriteNull(); break;
      }
   }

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

   public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer) =>
      reader is StoredJsonReader stored
         ? SystemTextJsonSerializer.Deserialize(stored.ReadStoredValue(), objectType)
         : SystemTextJsonSerializer.Deserialize(JToken.ReadFrom(reader).ToString(Formatting.None), objectType);
}
