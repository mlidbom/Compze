using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class StartsWithOrdinalIgnoreCase_
{
   [XF] public void is_true_for_a_start_the_string_has_in_another_case() =>
      "README.md".StartsWithOrdinalIgnoreCase("readme").Must().BeTrue();

   [XF] public void is_false_for_a_start_the_string_does_not_have_in_any_case() =>
      "README.md".StartsWithOrdinalIgnoreCase("reader").Must().BeFalse();

   [XF] public void is_true_in_the_Turkish_culture_too_for_a_start_with_an_uppercase_I_where_the_string_has_a_lowercase_i() =>
      InTheTurkishCulture(() => "file.txt".StartsWithOrdinalIgnoreCase("FILE")).Must().BeTrue();

   [XF] public void is_false_for_a_start_that_follows_a_culture_ignored_soft_hyphen_at_the_start_of_the_string() =>
      $"{SoftHyphen}README.md".StartsWithOrdinalIgnoreCase("readme").Must().BeFalse();
}
