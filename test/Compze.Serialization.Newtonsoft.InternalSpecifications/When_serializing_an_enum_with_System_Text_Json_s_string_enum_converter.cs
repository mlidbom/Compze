using System.Text.Json.Serialization;
using Compze.Tests.Infrastructure.XUnit;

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

   class Weather
   {
      public List<Sky?> Forecast { get; set; } = [];
      public Dictionary<string, Sky> ByDay { get; set; } = [];
   }
}
