using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>A consumer's converter defines the JSON for the value it handles. System.Text.Json uses it. Newtonsoft refuses a write<br/>
/// that would lose the chosen format, identifying the declaration and converter.</summary>
public class When_serializing_with_a_consumers_System_Text_Json_converter : SerializerTest
{
   [PCTSerializer] public void a_converter_on_a_member_writes_its_own_format_or_is_refused_when_written() =>
      AssertFormatOrRefusal(new Measurement { Count = 5 }, """
                                                           {
                                                             "Count": "5"
                                                           }
                                                           """, typeof(Measurement) + ".Count", typeof(IntegerAsText));

   [PCTSerializer] public void a_converter_on_a_type_writes_its_own_format_or_is_refused_when_written() =>
      AssertFormatOrRefusal(new Count(5), "5", typeof(Count).ToString(), typeof(CountAsNumberAttribute));

   [PCTSerializer] public void the_converter_on_a_declared_item_type_applies_even_when_the_list_holds_a_subtype() =>
      AssertFormatOrRefusal(new List<Count> { new DerivedCount(5) }, """
                                                                    [
                                                                      5
                                                                    ]
                                                                    """, typeof(Count).ToString(), typeof(CountAsNumberAttribute));

   [PCTSerializer] public void an_ignored_member_does_not_require_its_converter() =>
      DocumentSerializer.Serialize(new IgnoredMeasurement()).Must().Be("{}");

   void AssertFormatOrRefusal(object value, string expectedJson, string declaration, Type converter)
   {
      if(PCTSerializerAttribute.Serializer == Serializer.SystemTextJson)
      {
         DocumentSerializer.Serialize(value).Must().Be(expectedJson);
      } else
      {
         Invoking(() => DocumentSerializer.Serialize(value)).Must().Throw<NotSupportedException>().Which.Message
            .Must().Contain($"can't write {declaration} with the System.Text.Json converter {converter}");
      }
   }

   class Measurement
   {
      [JsonConverter(typeof(IntegerAsText))] public int Count { get; set; }
   }

   class IgnoredMeasurement
   {
      [JsonIgnore, JsonConverter(typeof(IntegerAsText))] public int Count { get; set; }
   }

   public class IntegerAsText : JsonConverter<int>
   {
      public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
         int.Parse(reader.GetString()!, CultureInfo.InvariantCulture);
      public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) =>
         writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
   }

   [CountAsNumber]
   class Count(int value)
   {
      public int Value { get; } = value;
   }

   class DerivedCount(int value) : Count(value);

   sealed class CountAsNumberAttribute : JsonConverterAttribute
   {
      public override JsonConverter CreateConverter(Type typeToConvert) => new CountAsNumberConverter();
   }

   class CountAsNumberConverter : JsonConverter<Count>
   {
      public override Count Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetInt32());
      public override void Write(Utf8JsonWriter writer, Count value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Value);
   }
}
