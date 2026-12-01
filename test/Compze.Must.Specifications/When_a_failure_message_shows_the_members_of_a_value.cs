using System.Globalization;

namespace Compze.Must.Specifications;

public class When_a_failure_message_shows_the_members_of_a_value : UniversalTestBase
{
   [XF] public void the_message_shows_members_in_ordinal_order_in_both_English_and_Swedish()
   {
      var temperatures = new Temperatures(uppsala: 5, åre: 1);
      var englishMessage = MessageIn("en-US");
      var swedishMessage = MessageIn("sv-SE");

      swedishMessage.Must().Be(englishMessage);
      englishMessage.Must().Contain("""
                                    {
                                      "Uppsala": 5,
                                      "_uppsala": 5,
                                      "Åre": 1
                                    }
                                    """);

      string MessageIn(string culture)
      {
         var originalCulture = CultureInfo.CurrentCulture;
         try
         {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            // Give each assertion its own serialization rules so each culture orders the members afresh.
            return Invoking(() => temperatures.Must(serialization: it => it.WithoutTypeNames()).Satisfy(it => it.Uppsala < it.Åre))
                  .Must().Throw<AssertionFailedException>().Which.Message;
         }
         finally
         {
            CultureInfo.CurrentCulture = originalCulture;
         }
      }
   }

   class Temperatures(int uppsala, int åre)
   {
      readonly int _uppsala = uppsala;
      public int Uppsala => _uppsala;
      public int Åre { get; } = åre;
   }
}
