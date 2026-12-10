using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests;

public class ToLowerInvariantIntentional_
{
   [XF] public void lower_cases_each_uppercase_letter_and_leaves_the_other_chars_as_they_are() =>
      "ReadMe-2.MD".ToLowerInvariantIntentional().Must().Be("readme-2.md");

   [XF] public void lower_cases_letters_beyond_ASCII_too() =>
      "ÅÄÖ Ñ Σ".ToLowerInvariantIntentional().Must().Be("åäö ñ σ");

   [XF] public void lower_cases_an_uppercase_I_to_a_dotted_i_in_the_Turkish_culture_too_where_the_culture_s_lower_case_of_it_is_a_dotless_i() =>
      InTheTurkishCulture(() => "FILE".ToLowerInvariantIntentional()).Must().Be("file");
}
