using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Internals.Contracts;

namespace Compze.Tessaging._private;

///<summary>Has System.Text.Json write a <see cref="TessageId"/> as its <see cref="Guid"/>'s string, and read it back, as a value and as the key of a<br/>
/// dictionary. <see cref="TessageId"/> carries it as its <see cref="JsonConverterAttribute"/>, so no <see cref="JsonSerializerOptions"/> need register it.</summary>
sealed class TessageIdJsonConverter : JsonConverter<TessageId>
{
   public override TessageId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetGuid());
   public override void Write(Utf8JsonWriter writer, TessageId value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);

   public override TessageId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(Guid.Parse(reader.GetString()._assert().NotNull()));
   public override void WriteAsPropertyName(Utf8JsonWriter writer, TessageId value, JsonSerializerOptions options) => writer.WritePropertyName(value.Value.ToString());
}
