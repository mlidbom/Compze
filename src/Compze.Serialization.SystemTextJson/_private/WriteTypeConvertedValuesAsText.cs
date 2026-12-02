using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions.Serialization._internal;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes a consumer's value with its bidirectional <see cref="TypeConverter"/>, also when its text is a dictionary key.</summary>
sealed class WriteTypeConvertedValuesAsText : JsonConverterFactory
{
   internal static bool AppliesTo(Type type) =>
      Nullable.GetUnderlyingType(type) == null && !type.IsDefined(typeof(JsonConverterAttribute), inherit: false)
   && TypeConverterForText.Of(type) != null
   && JsonTypeInfo.CreateJsonTypeInfo(type, JsonSerializerOptions.Default).Kind == JsonTypeInfoKind.Object;

   public override bool CanConvert(Type typeToConvert) => AppliesTo(typeToConvert);

   public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
      (JsonConverter)ForType.MakeGenericMethod(typeToConvert).Invoke(null, null)!;

   static readonly MethodInfo ForType = typeof(WriteTypeConvertedValuesAsText).GetMethod(nameof(For), BindingFlags.Static | BindingFlags.NonPublic)!;

   static JsonConverter For<T>() => new AsText<T>(TypeConverterForText.Of(typeof(T))!);

   sealed class AsText<T>(TypeConverter converter) : JsonConverter<T>
   {
      readonly TypeConverter _converter = converter;

      public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
         (T)_converter.ConvertFromInvariantString(reader.GetString()!)!;

      public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
         Read(ref reader, typeToConvert, options);

      public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
         writer.WriteStringValue(_converter.ConvertToInvariantString(value));

      public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
         writer.WritePropertyName(_converter.ConvertToInvariantString(value)!);
   }
}
