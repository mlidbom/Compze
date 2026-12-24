using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Internals.Contracts;

namespace Compze.Tessaging.Endpoints._private;

///<summary>Has System.Text.Json write an <see cref="EndpointId"/> as its <see cref="Guid"/>'s string, and read it back, as a value and as the key of a<br/>
/// dictionary. <see cref="EndpointId"/> carries it as its <see cref="JsonConverterAttribute"/>, so no <see cref="JsonSerializerOptions"/> need register it.</summary>
sealed class EndpointIdJsonConverter : JsonConverter<EndpointId>
{
   public override EndpointId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetGuid());
   public override void Write(Utf8JsonWriter writer, EndpointId value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);

   public override EndpointId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(Guid.Parse(reader.GetString()._assert().NotNull()));
   public override void WriteAsPropertyName(Utf8JsonWriter writer, EndpointId value, JsonSerializerOptions options) => writer.WritePropertyName(value.Value.ToString());
}
