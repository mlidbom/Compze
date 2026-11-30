using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

///<summary>Text is written as it reads, so that stored files read and diff as text, Japanese included: only what Compze's serializers<br/>
/// must escape is escaped.</summary>
public class When_serializing_text : SerializerTest
{
   static readonly string TextNeedingNoEscapes =
      $"ideographic space:{(char)0x3000} no-break space:{(char)0x00A0} kanji outside the BMP:{char.ConvertFromUtf32(0x20B9F)} kana:{(char)0x3042} html:<>&' plus:+";

   [PCTSerializer] public void text_json_doesnt_require_escaping_is_written_as_it_is() =>
      DocumentSerializer.Serialize(new HoldsText(TextNeedingNoEscapes)).Must().Be($$"""
                                                                                  {
                                                                                    "Text": "{{TextNeedingNoEscapes}}"
                                                                                  }
                                                                                  """);

   [PCTSerializer] public void the_quote_the_backslash_and_control_characters_are_escaped() =>
      DocumentSerializer.Serialize(new HoldsText("quote:\" backslash:\\ tab:\t newline:\n bell:\a")).Must().Be("""
                                                                                                             {
                                                                                                               "Text": "quote:\" backslash:\\ tab:\t newline:\n bell:\u0007"
                                                                                                             }
                                                                                                             """);

   [PCTSerializer] public void text_reads_back_as_it_was_written() =>
      DocumentSerializer.Deserialize<HoldsText>(DocumentSerializer.Serialize(new HoldsText(TextNeedingNoEscapes + "quote:\" tab:\t"))).Text
                        .Must().Be(TextNeedingNoEscapes + "quote:\" tab:\t");

   class HoldsText(string text)
   {
      public string Text { get; } = text;
   }
}
