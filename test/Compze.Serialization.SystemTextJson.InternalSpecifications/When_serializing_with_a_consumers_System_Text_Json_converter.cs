using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

///<summary>A consumer's converter defines the JSON for the value it handles.</summary>
public class When_serializing_with_a_consumers_System_Text_Json_converter : SerializerTest
{
   [XF] public void a_converter_on_a_member_writes_its_own_format() =>
      DocumentSerializer.Serialize(new Measurement { Count = 5 }).Must().Be("""
                                                                    {
                                                                      "Count": "5"
                                                                    }
                                                                    """);

   [XF] public void a_converter_on_a_type_writes_its_own_format() =>
      DocumentSerializer.Serialize(new Count(5)).Must().Be("5");

   [XF] public void the_converter_on_a_declared_item_type_applies_even_when_the_list_holds_a_subtype() =>
      DocumentSerializer.Serialize(new List<Count> { new DerivedCount(5) }).Must().Be("""
                                                                             [
                                                                               5
                                                                             ]
                                                                             """);

   [XF] public void an_ignored_member_does_not_require_its_converter() =>
      DocumentSerializer.Serialize(new IgnoredMeasurement()).Must().Be("{}");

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
