using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Compze.TypeIdentifiers;

namespace Compze.Internals.Serialization._private;

///<summary>The <see cref="ICompzeSerializer"/>: System.Text.Json with <see cref="CompzesJsonSerializerOptions"/>.</summary>
sealed class CompzesSystemTextJsonSerializer : ICompzeSerializer
{
   readonly JsonSerializerOptions _options;

   CompzesSystemTextJsonSerializer(JsonSerializerOptions options) => _options = options;

   internal static CompzesSystemTextJsonSerializer SkippingUnknownMembers(ITypeMap typeMap) =>
      new(CompzesJsonSerializerOptions.SkippingUnknownMembers(typeMap));

   ///<summary>A serializer of <paramref name="typeMap"/>'s types, with <paramref name="rulesOfTheSerializer"/>: see <see cref="CompzesJsonSerializerOptions.For"/>.</summary>
   internal CompzesSystemTextJsonSerializer(ITypeMap typeMap, params Action<JsonTypeInfo>[] rulesOfTheSerializer)
      : this(CompzesJsonSerializerOptions.For(typeMap, rulesOfTheSerializer)) {}

   public string Serialize(object value) => JsonSerializer.Serialize(value, value.GetType(), _options);

   public string Serialize(object value, Type declaredType) => JsonSerializer.Serialize(value, declaredType, _options);

   public byte[] SerializeToUtf8(object value, Type declaredType) => JsonSerializer.SerializeToUtf8Bytes(value, declaredType, _options);

   public object? Deserialize(Type type, string json) => JsonSerializer.Deserialize(json, type, _options);

   public object? DeserializeFromUtf8(Type type, ReadOnlySpan<byte> utf8) => JsonSerializer.Deserialize(utf8, type, _options);
}
