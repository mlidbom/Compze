using Compze.Tests.Infrastructure.XUnit;

// ReSharper disable UnusedAutoPropertyAccessor.Global
// ReSharper disable MemberCanBePrivate.Global

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

public class When_serializing_a_type_with_computed_properties : SerializerTest
{
   [PCTSerializer] public void it_is_read_back_whatever_collections_its_computed_properties_return()
   {
      var roundTripped = DocumentSerializer.Deserialize<Root>(DocumentSerializer.Serialize(new Root("taberu") { Readings = ["たべる"] }));

      roundTripped.Word.Must().Be("taberu");
      roundTripped.Readings.Must().SequenceEqual(["たべる"]);
   }

   [PCTSerializer] public void a_computed_property_is_written_so_that_a_constructor_parameter_of_its_name_is_given_its_value() =>
      DocumentSerializer.Serialize(new Root("taberu"))
                        .Must()
                        .Contain("\"Word\": \"taberu\"");

   class Root(string word)
   {
      readonly string _word = word;

      public string Word => _word;

      public List<string> Readings { get; set; } = [];

      public IEnumerable<string> ReadingsInCapitals => Readings.Select(it => it.ToUpperInvariant());

      public IReadOnlyList<string> WordTwice => [Word, Word];
   }
}
