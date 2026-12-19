using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Compze.Serialization.SystemTextJson._private;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._internal;

///<summary>Writes and reads a consumer's types with System.Text.Json and <see cref="CompzesJsonSerializerOptions"/>: the serializer each of<br/>
/// Compze's components that keeps or sends a consumer's types builds its own serializer on.</summary>
sealed class CompzesSystemTextJsonSerializer
{
   readonly JsonSerializerOptions _options;

   CompzesSystemTextJsonSerializer(JsonSerializerOptions options) => _options = options;

   ///<summary>A serializer of <paramref name="typeMap"/>'s types that skips a stored member the type doesn't have, where the strict one refuses it.</summary>
   internal static CompzesSystemTextJsonSerializer SkippingUnknownMembers(ITypeMap typeMap) =>
      new(CompzesJsonSerializerOptions.SkippingUnknownMembers(typeMap));

   ///<summary>A serializer of <paramref name="typeMap"/>'s types, with <paramref name="rulesOfTheSerializer"/>: see <see cref="CompzesJsonSerializerOptions.For"/>.</summary>
   internal CompzesSystemTextJsonSerializer(ITypeMap typeMap, params Action<JsonTypeInfo>[] rulesOfTheSerializer)
      : this(CompzesJsonSerializerOptions.For(typeMap, rulesOfTheSerializer)) {}

   ///<summary>Writes <paramref name="instance"/> as its own type.</summary>
   internal string Serialize(object instance) => JsonSerializer.Serialize(instance, instance.GetType(), _options);

   ///<summary>Writes <paramref name="instance"/> as a <paramref name="declaredType"/>: with a <c>$type</c> when it is of a type derived from it.</summary>
   internal string Serialize(object instance, Type declaredType) => JsonSerializer.Serialize(instance, declaredType, _options);

   internal object Deserialize(Type type, string json) => JsonSerializer.Deserialize(json, type, _options)!;

   internal TValue Deserialize<TValue>(string json) => (TValue)Deserialize(typeof(TValue), json);

   ///<summary>What <see cref="Serialize(object,Type)"/> writes, in UTF-8 without a byte order mark, as System.Text.Json writes it before it<br/>
   /// makes a .NET string of it.</summary>
   internal byte[] SerializeToUtf8(object instance, Type declaredType) => JsonSerializer.SerializeToUtf8Bytes(instance, declaredType, _options);

   ///<summary>The <paramref name="type"/> that <paramref name="utf8"/> holds, or null for JSON that holds null.</summary>
   internal object? DeserializeFromUtf8(Type type, ReadOnlySpan<byte> utf8) => JsonSerializer.Deserialize(utf8, type, _options);
}
