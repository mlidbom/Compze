using System.ComponentModel;
using Compze.Abstractions.Serialization._internal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using SystemTextJsonSerializer = System.Text.Json.JsonSerializer;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Newtonsoft writes a <see cref="JsonStringContract"/> through its <see cref="TypeConverter"/>. Give that converter the
/// stored string on read, including when Newtonsoft has already interpreted the string as a date.</summary>
sealed class ReadTypeConvertedValuesFromText : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract is JsonStringContract { Converter: null } && TypeConverterForText.Of(Nullable.GetUnderlyingType(contract.UnderlyingType) ?? contract.UnderlyingType) is {} converter)
         contract.Converter = new FromText(converter);
   }

   sealed class FromText(TypeConverter converter) : JsonConverter
   {
      readonly TypeConverter _converter = converter;
      public override bool CanConvert(Type objectType) => true;
      public override bool CanWrite => false;
      public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) => throw new NotSupportedException();

      public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer) =>
         reader.TokenType switch
         {
            JsonToken.Null when !objectType.IsValueType || Nullable.GetUnderlyingType(objectType) != null => null,
            JsonToken.String => _converter.ConvertFromInvariantString((string)reader.Value!),
            JsonToken.Date when reader is StoredJsonReader stored => _converter.ConvertFromInvariantString(SystemTextJsonSerializer.Deserialize<string>(stored.ReadStoredValue())!),
            _ => throw new JsonSerializationException($"Expected text for {objectType} at '{reader.Path}', found {reader.TokenType}.")
         };
   }
}
