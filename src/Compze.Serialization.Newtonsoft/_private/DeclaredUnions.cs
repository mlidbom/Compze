using System.Reflection;
using System.Text.Json;
using Compze.Abstractions.Serialization._internal;
using Compze.TypeIdentifiers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using JsonProperty = Newtonsoft.Json.Serialization.JsonProperty;
using JsonSerializer = Newtonsoft.Json.JsonSerializer;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Newtonsoft chooses a converter from the runtime type unless the member or collection declares one.
/// Only that declaration can authorize writing a union envelope, since the reader needs the declared union to restore it.</summary>
sealed class DeclaredUnions : IJsonContractModifier
{
   public void ModifyProperty(JsonProperty property, MemberInfo memberInfo, MemberSerialization memberSerialization)
   {
      if(property.Ignored || ForDeclaration(property.PropertyType) is not {} converter) return;
      property.Converter = converter;
      if(UnionJsonContract.IsUnion(property.PropertyType!))
      {
         property.Required = property.PropertyType!.IsValueType ? Required.Always : Required.AllowNull;
         property.DefaultValueHandling = DefaultValueHandling.Include;
      }
   }

   public void ModifyContract(JsonContract contract)
   {
      if(ForDeclaration(contract.UnderlyingType) is {} converter) contract.Converter = converter.WithoutDeclaration();
      if(contract is JsonArrayContract array && ForDeclaration(array.CollectionItemType) is {} item) array.ItemConverter = item;
      if(contract is JsonDictionaryContract dictionary && ForDeclaration(dictionary.DictionaryValueType) is {} value) dictionary.ItemConverter = value;
   }

   static Converter? ForDeclaration(Type? type)
   {
      if(type == null) return null;
      var underlying = Nullable.GetUnderlyingType(type) ?? type;
      return UnionJsonContract.IsUnion(underlying) ? new Converter(new UnionJsonContract(underlying), declared: true) : null;
   }

   sealed class Converter(UnionJsonContract union, bool declared) : JsonConverter
   {
      readonly UnionJsonContract _union = union;
      readonly bool _declared = declared;

      internal Converter WithoutDeclaration() => new(_union, declared: false);
      public override bool CanConvert(Type objectType) => true;

      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
      {
         if(value == null) { writer.WriteNull(); return; }
         var atRoot = writer.WriteState == WriteState.Start;
         writer.WriteStartObject();
         if(!_declared && !atRoot)
            throw new JsonSerializationException($"{UnionJsonContract.WhyItNeedsItsDeclaration(value.GetType())} Path '{writer.Path}'.");
         WriteEnvelopeContents(writer, value, serializer);
      }

      void WriteEnvelopeContents(JsonWriter writer, object value, JsonSerializer serializer)
      {
         try
         {
            var (id, active) = _union.ActiveCase(value, TypeMapOf(serializer));
            writer.WritePropertyName(UnionJsonContract.TypeProperty);
            writer.WriteValue(id.CanonicalString);
            writer.WritePropertyName(UnionJsonContract.ValueProperty);
            if(serializer.ContractResolver.ResolveContract(id.Type).Converter is Converter nested)
            {
               writer.WriteStartObject();
               nested.WriteEnvelopeContents(writer, active, serializer);
            } else serializer.Serialize(writer, active, id.Type);
            writer.WriteEndObject();
         }
         catch(FormatException invalid) { throw new JsonSerializationException($"{invalid.Message} Path '{writer.Path}'.", invalid); }
      }

      public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
      {
         if(reader.TokenType == JsonToken.Null && (!objectType.IsValueType || Nullable.GetUnderlyingType(objectType) != null)) return null;
         var path = reader.Path;
         try
         {
            var envelope = reader is StoredJsonReader stored
                              ? JsonElement.Parse(stored.ReadStoredValue())
                              : JsonElement.Parse(JToken.ReadFrom(reader).ToString(Formatting.None));
            return _union.Read(envelope, TypeMapOf(serializer), (payload, type) => ReadCase(payload, type, serializer));
         }
         catch(Exception invalid) when(invalid is FormatException or System.Text.Json.JsonException or global::Newtonsoft.Json.JsonException)
         {
            throw new JsonSerializationException($"Cannot read {objectType} at '{path}'. {invalid.Message}", invalid);
         }
      }

      static object? ReadCase(JsonElement payload, Type type, JsonSerializer serializer)
      {
         // Newtonsoft coerces e.g. a number to a string and a fractional number to an integer. A union's discriminator promises the type.
         if(serializer.ContractResolver.ResolveContract(type) is JsonPrimitiveContract { Converter: null } && !FitsPrimitive(payload, type))
            throw new JsonSerializationException($"The $value must be a JSON value of the type identified by $type ({type}).");
         using var reader = new StoredJsonReader(payload.GetRawText());
         return serializer.Deserialize(reader, type);
      }

      static bool FitsPrimitive(JsonElement payload, Type type) => Type.GetTypeCode(type) switch
      {
         TypeCode.Char or TypeCode.String or TypeCode.DateTime => payload.ValueKind == JsonValueKind.String,
         TypeCode.Boolean => payload.ValueKind is JsonValueKind.True or JsonValueKind.False,
         TypeCode.Single or TypeCode.Double => payload.ValueKind == JsonValueKind.Number
                                           || payload.ValueKind == JsonValueKind.String && payload.GetString() is "NaN" or "Infinity" or "-Infinity",
         TypeCode.Decimal => payload.ValueKind == JsonValueKind.Number,
         TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32
                        or TypeCode.Int64 or TypeCode.UInt64 => payload.ValueKind == JsonValueKind.Number && payload.GetRawText().AsSpan().IndexOfAny('.', 'e', 'E') < 0,
         _ => true
      };

      static ITypeMap TypeMapOf(JsonSerializer serializer) => ((TypeMapSerializationBinder)serializer.SerializationBinder).TypeMap;
   }
}
