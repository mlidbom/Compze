using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class IndexOfOrdinal_of_a_string
{
   [XF] public void is_the_index_of_its_first_occurrence() =>
      "one two two".IndexOfOrdinal("two").Must().Be(4);

   [XF] public void is_minus_one_when_the_string_does_not_hold_it() =>
      "one two".IndexOfOrdinal("three").Must().Be(-1);

   [XF] public void is_minus_one_when_the_string_holds_it_only_in_another_case() =>
      "one TWO".IndexOfOrdinal("two").Must().Be(-1);

   [XF] public void is_minus_one_when_the_string_holds_it_only_with_a_culture_ignored_soft_hyphen_inside_it() =>
      $"one tw{SoftHyphen}o".IndexOfOrdinal("two").Must().Be(-1);
}
