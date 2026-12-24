using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Contracts;

namespace Compze.Abstractions._private;

#pragma warning disable CA1812 // Instantiated by System.Text.Json through EntityId's [JsonConverter(typeof(...))] attribute.
///<summary>Has System.Text.Json write an <see cref="EntityId"/> as its <see cref="Guid"/>'s string, and read it back, as a value and as the key of a<br/>
/// dictionary. <see cref="EntityId"/> carries it as its <see cref="JsonConverterAttribute"/>, so no <see cref="JsonSerializerOptions"/> need register it.</summary>
sealed class EntityIdJsonConverter : JsonConverter<EntityId>
{
   public override EntityId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetGuid());
   public override void Write(Utf8JsonWriter writer, EntityId value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);

   public override EntityId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(Guid.Parse(reader.GetString()._assert().NotNull()));
   public override void WriteAsPropertyName(Utf8JsonWriter writer, EntityId value, JsonSerializerOptions options) => writer.WritePropertyName(value.Value.ToString());
}
