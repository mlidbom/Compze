using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using NewtonsoftJsonSerializer = Newtonsoft.Json.JsonSerializer;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>A <see cref="JsonValue"/> created from a CLR value can still hold that value, awaiting a serializer to decide its JSON.
/// When the node asks for its declared type's converter, write the value through the enclosing Compze serializer.</summary>
sealed class JsonNodesHoldingClrValues(NewtonsoftJsonSerializer serializer) : JsonConverterFactory
{
   readonly NewtonsoftJsonSerializer _serializer = serializer;
   static readonly ConditionalWeakTable<NewtonsoftJsonSerializer, JsonSerializerOptions> Options = new();

   internal static JsonElement AsJson(JsonNode node, NewtonsoftJsonSerializer serializer) =>
      JsonSerializer.SerializeToElement(node, Options.GetValue(serializer, static enclosing => new JsonSerializerOptions
      {
         NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
         Converters = { new JsonNodesHoldingClrValues(enclosing) }
      }));

   public override bool CanConvert(Type typeToConvert) => !typeof(JsonNode).IsAssignableFrom(typeToConvert) && typeToConvert != typeof(JsonElement) && typeToConvert != typeof(JsonDocument);

   public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) => new ClrValue(typeToConvert, _serializer);

   sealed class ClrValue(Type declaredType, NewtonsoftJsonSerializer serializer) : JsonConverter<object>
   {
      readonly Type _declaredType = declaredType;
      readonly NewtonsoftJsonSerializer _serializer = serializer;

      public override bool CanConvert(Type typeToConvert) => typeToConvert == _declaredType;
      public override object Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

      public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
      {
         using var text = new StringWriter(CultureInfo.InvariantCulture);
         _serializer.Serialize(text, value, _declaredType);
         writer.WriteRawValue(text.ToString());
      }
   }
}
