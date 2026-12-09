using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class EndsWithOrdinal_of_a_char
{
   [XF] public void is_true_for_the_char_the_string_ends_with() =>
      "<tag>".EndsWithOrdinal('>').Must().BeTrue();

   [XF] public void is_false_for_a_char_the_string_does_not_end_with() =>
      "<tag".EndsWithOrdinal('>').Must().BeFalse();

   [XF] public void is_false_for_the_char_the_string_ends_with_in_another_case() =>
      "readmE".EndsWithOrdinal('e').Must().BeFalse();

   [XF] public void is_false_for_a_char_that_a_culture_ignored_soft_hyphen_at_the_end_of_the_string_follows() =>
      $"<tag>{SoftHyphen}".EndsWithOrdinal('>').Must().BeFalse();
}
