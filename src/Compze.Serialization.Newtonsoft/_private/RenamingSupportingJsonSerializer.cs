using Compze.TypeIdentifiers;
using Compze.Abstractions.Serialization._internal;
using Newtonsoft.Json;

namespace Compze.Serialization.Newtonsoft._private;

class RenamingSupportingJsonSerializer : IJsonSerializer
{
   readonly JsonSerializerSettings _jsonSettings;
   readonly RenamingDecorator _renamingDecorator;

   protected internal RenamingSupportingJsonSerializer(JsonSerializerSettings jsonSettings, ITypeMap typeMap)
   {
      _jsonSettings = jsonSettings;
      _renamingDecorator = new RenamingDecorator(typeMap);
   }

   public string Serialize(object instance) => _renamingDecorator.ReplaceTypeNames(JsonConvert.SerializeObject(instance, Formatting.Indented, _jsonSettings));

   ///<summary>Writes <paramref name="instance"/> as a <paramref name="declaredType"/>: with a <c>$type</c> when it is of a type derived from it.</summary>
   public string Serialize(object instance, Type declaredType) => _renamingDecorator.ReplaceTypeNames(JsonConvert.SerializeObject(instance, declaredType, Formatting.Indented, _jsonSettings));

   public object Deserialize(Type type, string json)
   {
      json = _renamingDecorator.RestoreTypeNames(json);
      return JsonConvert.DeserializeObject(json, type, _jsonSettings)!;
   }
}
