using System.Text.Json.Serialization;
using Compze.Tests.Infrastructure.XUnit;

// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable MemberCanBePrivate.Global

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

public class When_serializing_members_that_System_Text_Json_ignores : SerializerTest
{
   [PCTSerializer] public void they_are_left_out_as_System_Text_Json_leaves_them_out() =>
      new Root("taberu", null, 0)
        ._(DocumentSerializer.Serialize)
        .Must()
        .Be("""
            {
              "Word": "taberu"
            }
            """);

   [PCTSerializer] public void those_left_out_only_when_null_or_default_are_written_when_they_hold_something_else() =>
      new Root("taberu", "to eat", 3)
        ._(DocumentSerializer.Serialize)
        .Must()
        .Be("""
            {
              "Word": "taberu",
              "Meaning": "to eat",
              "Count": 3
            }
            """);

   class Root(string word, string? meaning, int count)
   {
      public string Word { get; } = word;

      [JsonIgnore] public string Shouted => Word.ToUpperInvariant();

      [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Meaning { get; } = meaning;

      [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Count { get; } = count;
   }
}
