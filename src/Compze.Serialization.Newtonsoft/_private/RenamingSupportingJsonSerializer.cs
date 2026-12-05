using Compze.TypeIdentifiers;
using Compze.Abstractions.Serialization._internal;
using System.Runtime.ExceptionServices;
using Newtonsoft.Json;

namespace Compze.Serialization.Newtonsoft._private;

class RenamingSupportingJsonSerializer : IJsonSerializer
{
   readonly JsonSerializerSettings _forReading;
   readonly JsonSerializerSettings _forWriting;

   ///<remarks>The settings are copied, with a <see cref="TypeMapSerializationBinder"/> over this container's <paramref name="typeMap"/>. The copy<br/>
   /// keeps the settings' contract resolver, so the contracts Newtonsoft caches in it are shared with every other serializer's.</remarks>
   protected internal RenamingSupportingJsonSerializer(RenamingAndNonPublicMembersSupportingJsonSettings settings, ITypeMap typeMap)
   {
      var binder = new TypeMapSerializationBinder(typeMap);
      _forReading = new JsonSerializerSettings(settings.ForReading) { SerializationBinder = binder };
      _forWriting = new JsonSerializerSettings(settings.ForWriting) { SerializationBinder = binder };
   }

   public string Serialize(object instance) => JsonConvert.SerializeObject(instance, Formatting.Indented, _forWriting);

   ///<summary>Writes <paramref name="instance"/> as a <paramref name="declaredType"/>: with a <c>$type</c> when it is of a type derived from it.</summary>
   public string Serialize(object instance, Type declaredType)
   {
      if(instance != null && (declaredType == typeof(object) || declaredType.IsInterface) && UnionJsonContract.IsUnion(instance.GetType()))
         throw new JsonSerializationException(UnionJsonContract.WhyItNeedsItsDeclaration(instance.GetType()));
      if(instance?.GetType() != declaredType && _forWriting.ContractResolver!.ResolveContract(declaredType).Converter is RefuseUnsupportedSystemTextJsonConverters.RefusedConverter refused)
         throw refused.Exception();
      return JsonConvert.SerializeObject(instance, declaredType, Formatting.Indented, _forWriting);
   }

   ///<remarks>Newtonsoft wraps what its contracts throw in an exception of its own, about the extension data it set. A stored member<br/>
   /// <see cref="RefuseMembersTheTypeDoesntHave"/> refuses is thrown as itself instead, saying what to do about it.</remarks>
   public object Deserialize(Type type, string json)
   {
      try
      {
         using var reader = new StoredJsonReader(json);
         return JsonSerializer.CreateDefault(_forReading).Deserialize(reader, type)!;
      }
      catch(JsonSerializationException wrapper) when(wrapper.InnerException is RefuseMembersTheTypeDoesntHave.StoredMemberRefused refused)
      {
         ExceptionDispatchInfo.Throw(refused);
         throw;
      }
   }
}
