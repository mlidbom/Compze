using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using SystemTextJsonConverter = System.Text.Json.Serialization.JsonConverterAttribute;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Refuses a write that would silently ignore a consumer's <see cref="SystemTextJsonConverter"/>. A member can override its<br/>
/// type's converter. A type's converter also applies where the type is declared as a collection item or dictionary value or key.</summary>
///<remarks>Newtonsoft chooses a contract by the value's runtime type when writing. Checking the declaration as well catches a converter<br/>
/// on a base type even when the value is derived, and one that would write null in its own format. Reads of previously stored data keep<br/>
/// their original Newtonsoft contract.</remarks>
sealed class RefuseUnsupportedSystemTextJsonConverters : IJsonContractModifier
{
   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(property.Ignored || property.Converter != null || property.PropertyType is not {} type) return;
      var refusal = memberInfo.GetCustomAttribute<SystemTextJsonConverter>(inherit: false) is {} attribute
                       ? RefusalFor(attribute, type, $"{memberInfo.DeclaringType}.{memberInfo.Name}")
                       : RefusalFor(type);
      if(refusal == null) return;

      var shouldSerialize = property.ShouldSerialize;
      property.ShouldSerialize = owner =>
      {
         if(shouldSerialize?.Invoke(owner) == false || IsOmitted(property, owner)) return false;
         throw refusal.Exception();
      };
   }

   static bool IsOmitted(JsonProperty property, object owner) =>
      property.NullValueHandling == NullValueHandling.Ignore && property.ValueProvider!.GetValue(owner) == null
   || property.DefaultValueHandling.HasValue && property.DefaultValueHandling.Value.HasFlag(DefaultValueHandling.Ignore)
   && Equals(property.ValueProvider!.GetValue(owner), property.DefaultValue ?? (property.PropertyType!.IsValueType ? Activator.CreateInstance(property.PropertyType) : null));

   public void ModifyContract(JsonContract contract)
   {
      contract.Converter ??= RefusalFor(contract.UnderlyingType);
      var itemType = contract switch
      {
         JsonArrayContract array => array.CollectionItemType,
         JsonDictionaryContract dictionary => dictionary.DictionaryValueType,
         _ => null
      };
      if(itemType != null && RefusalFor(itemType) is {} refusedItem)
         contract.OnSerializingCallbacks.Add((_, _) => throw refusedItem.Exception());
      if(contract is JsonDictionaryContract { DictionaryKeyType: {} keyType } keys && RefusalFor(keyType) is {} refusedKey)
         keys.DictionaryKeyResolver = _ => throw refusedKey.Exception();
   }

   static RefusedConverter? RefusalFor(Type type)
   {
      type = Nullable.GetUnderlyingType(type) ?? type;
      if(type.GetCustomAttribute<SystemTextJsonConverter>(inherit: false) is not {} attribute || CompzesIdType.Of(type) != null
      || type.IsDefined(typeof(JsonConverterAttribute), inherit: true)) return null;
      return RefusalFor(attribute, type, type.ToString());
   }

   static RefusedConverter? RefusalFor(SystemTextJsonConverter attribute, Type type, string declaration) =>
      HonourSystemTextJsonStringEnums.Supports(attribute, type) ? null : new RefusedConverter(attribute.ConverterType ?? attribute.GetType(), declaration);

   ///<summary>The write-only refusal on a type's contract. A factory attribute may supply its converter in code, in which case<br/>
   /// the message identifies the attribute that chose the format.</summary>
   internal sealed class RefusedConverter(Type converter, string declaration) : JsonConverter
   {
      readonly string _message = $"Compze's Newtonsoft serializer can't write {declaration} with the System.Text.Json converter {converter}. "
                               + "Writing it with Newtonsoft's default contract could change the stored JSON. Use Compze's System.Text.Json serializer or supply a matching Newtonsoft converter.";

      internal NotSupportedException Exception() => new(_message);
      public override bool CanConvert(Type objectType) => true;
      public override bool CanRead => false;
      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) => throw Exception();
      public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer) => throw Exception();
   }
}
