using Compze.TypeIdentifiers;
using Compze.Abstractions.Serialization._internal;
using Newtonsoft.Json;

namespace Compze.Serialization.Newtonsoft._private;

class RenamingSupportingJsonSerializer : IJsonSerializer
{
   readonly JsonSerializerSettings _jsonSettings;

   ///<remarks>The settings are copied, with a <see cref="TypeMapSerializationBinder"/> over this container's <paramref name="typeMap"/>. The copy<br/>
   /// keeps the settings' contract resolver, so the contracts Newtonsoft caches in it are shared with every other serializer's.</remarks>
   protected internal RenamingSupportingJsonSerializer(JsonSerializerSettings jsonSettings, ITypeMap typeMap) =>
      _jsonSettings = new JsonSerializerSettings(jsonSettings) { SerializationBinder = new TypeMapSerializationBinder(typeMap) };

   public string Serialize(object instance) => JsonConvert.SerializeObject(instance, Formatting.Indented, _jsonSettings);

   ///<summary>Writes <paramref name="instance"/> as a <paramref name="declaredType"/>: with a <c>$type</c> when it is of a type derived from it.</summary>
   public string Serialize(object instance, Type declaredType) => JsonConvert.SerializeObject(instance, declaredType, Formatting.Indented, _jsonSettings);

   public object Deserialize(Type type, string json) => JsonConvert.DeserializeObject(json, type, _jsonSettings)!;
}
