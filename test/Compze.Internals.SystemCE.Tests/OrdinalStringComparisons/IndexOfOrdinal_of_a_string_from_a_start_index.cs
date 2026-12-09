using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class IndexOfOrdinal_of_a_string_from_a_start_index
{
   [XF] public void is_the_index_of_its_first_occurrence_after_the_start_index() =>
      "two one two".IndexOfOrdinal("two", 1).Must().Be(8);

   [XF] public void is_the_start_index_when_it_occurs_there() =>
      "one two two".IndexOfOrdinal("two", 4).Must().Be(4);

   [XF] public void is_minus_one_when_the_string_holds_it_only_before_the_start_index() =>
      "two one".IndexOfOrdinal("two", 1).Must().Be(-1);

   [XF] public void is_minus_one_when_the_string_holds_it_after_the_start_index_only_in_another_case() =>
      "two TWO".IndexOfOrdinal("two", 1).Must().Be(-1);

   [XF] public void is_minus_one_when_the_string_holds_it_after_the_start_index_only_with_a_culture_ignored_soft_hyphen_inside_it() =>
      $"two tw{SoftHyphen}o".IndexOfOrdinal("two", 1).Must().Be(-1);
}
