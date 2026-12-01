using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using JsonProperty = Newtonsoft.Json.Serialization.JsonProperty;
using JsonSerializer = Newtonsoft.Json.JsonSerializer;
using SystemTextJsonConverter = System.Text.Json.Serialization.JsonConverterAttribute;
using SystemTextJsonSerializer = System.Text.Json.JsonSerializer;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Honours the BCL's string-enum converter on a member or on the enum itself. On the enum, it also applies to collection items<br/>
/// and dictionary values. An attribute on a collection member describes the whole collection.</summary>
sealed class HonourSystemTextJsonStringEnums : IJsonContractModifier
{
   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(property.Converter == null && property.PropertyType is {} type && Supports(memberInfo.GetCustomAttribute<SystemTextJsonConverter>(inherit: false), type))
         property.Converter = EnumAsText.Instance;
   }

   public void ModifyContract(JsonContract contract)
   {
      var type = Nullable.GetUnderlyingType(contract.UnderlyingType) ?? contract.UnderlyingType;
      if(type.IsEnum && contract.Converter == null && Supports(type.GetCustomAttribute<SystemTextJsonConverter>(inherit: false), type)) contract.Converter = EnumAsText.Instance;
      if(contract is JsonDictionaryContract { DictionaryKeyType: { IsEnum: true } key } dictionary
      && Supports(key.GetCustomAttribute<SystemTextJsonConverter>(inherit: false), key)
      && key.GetFields(BindingFlags.Public | BindingFlags.Static).Any(HasCustomKeySpelling))
         dictionary.DictionaryKeyResolver = _ => throw new NotSupportedException($"Compze's Newtonsoft serializer can't write dictionary keys of {key} with custom enum names. "
                                                                               + "Newtonsoft formats and reads dictionary keys separately from the enum's value converter.");
   }

   static bool HasCustomKeySpelling(FieldInfo member) =>
      member.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name is {} stored && stored != member.Name
   || member.GetCustomAttribute<EnumMemberAttribute>()?.Value is {} newtonsoft && newtonsoft != member.Name;

   internal static bool Supports(SystemTextJsonConverter? attribute, Type type)
   {
      var enumType = Nullable.GetUnderlyingType(type) ?? type;
      if(!enumType.IsEnum || attribute?.ConverterType is not {} converter) return false;
      return converter == typeof(JsonStringEnumConverter)
          || converter.IsGenericType && converter.GetGenericTypeDefinition() == typeof(JsonStringEnumConverter<>) && converter.GenericTypeArguments[0] == enumType;
   }

   ///<summary>Uses the BCL's own enum spelling, including <see cref="JsonStringEnumMemberNameAttribute"/>, flags and its numeric<br/>
   /// fallback for an unnamed value. Newtonsoft supplies the surrounding document's string escaping and indentation.</summary>
   sealed class EnumAsText : global::Newtonsoft.Json.JsonConverter
   {
      internal static readonly EnumAsText Instance = new();
      static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };

      public override bool CanConvert(Type objectType) => (Nullable.GetUnderlyingType(objectType) ?? objectType).IsEnum;

      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
      {
         var json = SystemTextJsonSerializer.SerializeToElement(value, value!.GetType(), Options);
         if(json.ValueKind == JsonValueKind.String) writer.WriteValue(json.GetString());
         else writer.WriteRawValue(json.GetRawText());
      }

      public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer) =>
         reader.TokenType switch
         {
            JsonToken.Null when Nullable.GetUnderlyingType(objectType) != null => null,
            JsonToken.String => SystemTextJsonSerializer.SerializeToElement((string)reader.Value!).Deserialize(objectType, Options),
            JsonToken.Date when reader is StoredJsonReader stored => SystemTextJsonSerializer.Deserialize(stored.DateTokenAsJsonString(), objectType, Options),
            JsonToken.Integer => SystemTextJsonSerializer.Deserialize(Convert.ToString(reader.Value, CultureInfo.InvariantCulture)!, objectType, Options),
            _ => throw new JsonSerializationException($"Expected an enum name or integer at '{reader.Path}', found {reader.TokenType}.")
         };
   }
}
