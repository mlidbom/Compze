using Compze.TypeIdentifiers;
using Compze.Abstractions.Serialization._internal;
using System.Runtime.ExceptionServices;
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
   public string Serialize(object instance, Type declaredType)
   {
      if(instance != null && (declaredType == typeof(object) || declaredType.IsInterface) && UnionJsonContract.IsUnion(instance.GetType()))
         throw new JsonSerializationException(UnionJsonContract.WhyItNeedsItsDeclaration(instance.GetType()));
      if(instance?.GetType() != declaredType && _jsonSettings.ContractResolver!.ResolveContract(declaredType).Converter is RefuseUnsupportedSystemTextJsonConverters.RefusedConverter refused)
         throw refused.Exception();
      return JsonConvert.SerializeObject(instance, declaredType, Formatting.Indented, _jsonSettings);
   }

   ///<remarks>Newtonsoft wraps what its contracts throw in an exception of its own, about the extension data it set. A stored member<br/>
   /// <see cref="RefuseMembersTheTypeDoesntHave"/> refuses is thrown as itself instead, saying what to do about it.</remarks>
   public object Deserialize(Type type, string json)
   {
      try
      {
         using var reader = new StoredJsonReader(json);
         return JsonSerializer.CreateDefault(_jsonSettings).Deserialize(reader, type)!;
      }
      catch(JsonSerializationException wrapper) when(wrapper.InnerException is RefuseMembersTheTypeDoesntHave.StoredMemberRefused refused)
      {
         ExceptionDispatchInfo.Throw(refused);
         throw;
      }
   }
}
