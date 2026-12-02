using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using JsonProperty = Newtonsoft.Json.Serialization.JsonProperty;
using JsonSerializer = Newtonsoft.Json.JsonSerializer;
using SystemTextJsonSerializer = System.Text.Json.JsonSerializer;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>A <see cref="JsonElement"/>, <see cref="JsonDocument"/> or <see cref="JsonNode"/> holds the JSON to store.
/// Even a key spelled <c>$type</c> is part of that JSON.</summary>
sealed class WriteSystemTextJsonInline(bool mustReadBackAsJsonValue = false) : JsonConverter, IJsonContractModifier
{
   static readonly WriteSystemTextJsonInline ForJsonValue = new(mustReadBackAsJsonValue: true);
   readonly bool _mustReadBackAsJsonValue = mustReadBackAsJsonValue;

   public override bool CanConvert(Type objectType) =>
      objectType == typeof(JsonElement) || objectType == typeof(JsonElement?) || objectType == typeof(JsonDocument) || typeof(JsonNode).IsAssignableFrom(objectType);

   public void ModifyContract(JsonContract contract)
   {
      if(CanConvert(contract.UnderlyingType))
         contract.Converter = typeof(JsonValue).IsAssignableFrom(contract.UnderlyingType) ? ForJsonValue : this;
      if(contract is JsonArrayContract array) array.ItemConverter ??= ForDeclaredNodeType(array.CollectionItemType);
      if(contract is JsonDictionaryContract dictionary) dictionary.ItemConverter ??= ForDeclaredNodeType(dictionary.DictionaryValueType);
   }

   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization) =>
      property.Converter ??= ForDeclaredNodeType(property.PropertyType);

   JsonConverter? ForDeclaredNodeType(Type? type) => type == typeof(JsonValue) ? ForJsonValue : type == typeof(JsonNode) ? this : null;

   public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
   {
      switch(value)
      {
         case JsonElement element: Write(writer, element); break;
         case JsonDocument document: Write(writer, document.RootElement); break;
         case JsonNode node:
            var json = JsonNodesHoldingClrValues.AsJson(node, serializer);
            if(_mustReadBackAsJsonValue && json.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
               throw new JsonSerializationException($"Cannot store {json.ValueKind} at '{writer.Path}' as a JsonValue. Declare it as JsonNode to read it back.");
            Write(writer, json);
            break;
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
