using System.Text.Json.Serialization;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

public class When_serializing_an_enum_with_System_Text_Json_s_string_enum_converter : SerializerTest
{
   const string StoredMembers = """
                                {
                                  "Today": "Friday",
                                  "Tomorrow": "Saturday",
                                  "Yesterday": null,
                                  "Unmarked": 1
                                }
                                """;

   [PCTSerializer] public void only_the_marked_members_are_written_as_names_and_a_nullable_enum_may_hold_null() =>
      DocumentSerializer.Serialize(new Week { Today = DayOfWeek.Friday, Tomorrow = DayOfWeek.Saturday, Yesterday = null, Unmarked = DayOfWeek.Monday })
                        .Must().Be(StoredMembers);

   [PCTSerializer] public void both_enum_members_read_the_stored_names_and_a_nullable_enum_reads_null()
   {
      var week = DocumentSerializer.Deserialize<Week>(StoredMembers);
      week.Today.Must().Be(DayOfWeek.Friday);
      week.Tomorrow.Must().Be(DayOfWeek.Saturday);
      week.Yesterday.Must().BeNull();
      week.Unmarked.Must().Be(DayOfWeek.Monday);
   }

   class Week
   {
      [JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] public DayOfWeek Today { get; set; }
      [JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] public DayOfWeek? Tomorrow { get; set; }
      [JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] public DayOfWeek? Yesterday { get; set; } = DayOfWeek.Thursday;
      public DayOfWeek Unmarked { get; set; }
   }

   const string StoredItems = """
                              {
                                "Forecast": [
                                  "partly cloudy",
                                  null,
                                  99
                                ],
                                "ByDay": {
                                  "Wednesday": "Rain"
                                }
                              }
                              """;

   [PCTSerializer] public void an_attribute_on_the_enum_applies_to_list_items_and_dictionary_values_including_custom_names_and_unnamed_numbers() =>
      DocumentSerializer.Serialize(new Weather { Forecast = [Sky.PartlyCloudy, null, (Sky)99], ByDay = { ["Wednesday"] = Sky.Rain } }).Must().Be(StoredItems);

   [PCTSerializer] public void the_stored_list_items_and_dictionary_values_read_back_as_the_enum()
   {
      var weather = DocumentSerializer.Deserialize<Weather>(StoredItems);
      weather.Forecast.Must().Satisfy(items => items is [Sky.PartlyCloudy, null, (Sky)99]);
      weather.ByDay["Wednesday"].Must().Be(Sky.Rain);
   }

   [JsonConverter(typeof(JsonStringEnumConverter<Sky>))]
   enum Sky { Rain, [JsonStringEnumMemberName("partly cloudy")] PartlyCloudy }

   [PCTSerializer] public void a_dictionary_key_with_a_custom_enum_name_keeps_its_spelling_or_is_refused_when_written()
   {
      var dictionary = new Dictionary<Sky, int> { [Sky.PartlyCloudy] = 3 };
      if(PCTSerializerAttribute.Serializer == Serializer.SystemTextJson)
         DocumentSerializer.Serialize(dictionary).Must().Be("""
                                                           {
                                                             "partly cloudy": 3
                                                           }
                                                           """);
      else
         Invoking(() => DocumentSerializer.Serialize(dictionary)).Must().Throw<NotSupportedException>().Which.Message.Must().Contain("custom enum names");
   }

   [PCTSerializer] public void a_custom_enum_name_that_looks_like_a_date_is_read_as_its_exact_text() =>
      DocumentSerializer.Deserialize<Edition>("\"2030-01-02T03:04:05.000+01:00\"").Must().Be(Edition.First);

   [JsonConverter(typeof(JsonStringEnumConverter<Edition>))]
   enum Edition { [JsonStringEnumMemberName("2030-01-02T03:04:05.000+01:00")] First }

   class Weather
   {
      public List<Sky?> Forecast { get; set; } = [];
      public Dictionary<string, Sky> ByDay { get; set; } = [];
   }
}
