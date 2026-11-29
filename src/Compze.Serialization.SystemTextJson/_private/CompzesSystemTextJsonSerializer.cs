using System.Text.Json;
using Compze.Abstractions.Serialization._internal;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes and reads a consumer's types with System.Text.Json and <see cref="CompzesJsonSerializerOptions"/>.</summary>
class CompzesSystemTextJsonSerializer : IJsonSerializer
{
   readonly JsonSerializerOptions _options;

   internal CompzesSystemTextJsonSerializer(JsonSerializerOptions options) => _options = options;

   public string Serialize(object instance) => JsonSerializer.Serialize(instance, instance.GetType(), _options);

   ///<summary>Writes <paramref name="instance"/> as a <paramref name="declaredType"/>: with a <c>$type</c> when it is of a type derived from it.</summary>
   public string Serialize(object instance, Type declaredType) => JsonSerializer.Serialize(instance, declaredType, _options);

   public object Deserialize(Type type, string json) => JsonSerializer.Deserialize(json, type, _options)!;
}
