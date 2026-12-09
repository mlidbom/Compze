using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class EndsWithOrdinalIgnoreCase_
{
   [XF] public void is_true_for_an_ending_the_string_has_in_another_case() =>
      "README.md".EndsWithOrdinalIgnoreCase(".MD").Must().BeTrue();

   [XF] public void is_false_for_an_ending_the_string_does_not_have_in_any_case() =>
      "README.md".EndsWithOrdinalIgnoreCase(".TXT").Must().BeFalse();

   [XF] public void is_true_in_the_Turkish_culture_too_for_an_ending_with_an_uppercase_I_where_the_string_has_a_lowercase_i() =>
      InTheTurkishCulture(() => "profile".EndsWithOrdinalIgnoreCase("FILE")).Must().BeTrue();

   [XF] public void is_false_for_an_ending_that_a_culture_ignored_soft_hyphen_at_the_end_of_the_string_follows() =>
      $"README.md{SoftHyphen}".EndsWithOrdinalIgnoreCase(".md").Must().BeFalse();
}
