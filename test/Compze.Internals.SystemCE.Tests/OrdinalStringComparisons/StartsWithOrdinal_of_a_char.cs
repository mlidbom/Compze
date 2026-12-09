using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class StartsWithOrdinal_of_a_char
{
   [XF] public void is_true_for_the_char_the_string_starts_with() =>
      "<tag>".StartsWithOrdinal('<').Must().BeTrue();

   [XF] public void is_false_for_a_char_the_string_does_not_start_with() =>
      "tag>".StartsWithOrdinal('<').Must().BeFalse();

   [XF] public void is_false_for_the_char_the_string_starts_with_in_another_case() =>
      "Readme".StartsWithOrdinal('r').Must().BeFalse();

   [XF] public void is_false_for_a_char_that_follows_a_culture_ignored_soft_hyphen_at_the_start_of_the_string() =>
      $"{SoftHyphen}<tag>".StartsWithOrdinal('<').Must().BeFalse();
}
