using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class IndexOfOrdinal_of_a_char_from_a_start_index
{
   [XF] public void is_the_index_of_its_first_occurrence_after_the_start_index() =>
      "a}b}".IndexOfOrdinal('}', 2).Must().Be(3);

   [XF] public void is_the_start_index_when_it_occurs_there() =>
      "a}b}".IndexOfOrdinal('}', 1).Must().Be(1);

   [XF] public void is_minus_one_when_the_string_holds_it_only_before_the_start_index() =>
      "a}bc".IndexOfOrdinal('}', 2).Must().Be(-1);

   [XF] public void is_minus_one_when_the_string_holds_it_after_the_start_index_only_in_another_case() =>
      "a TWO".IndexOfOrdinal('t', 1).Must().Be(-1);

   [XF] public void is_minus_one_when_the_string_holds_it_after_the_start_index_only_as_an_e_followed_by_a_combining_acute_accent() =>
      $"{EWithAnAcuteAccent} cafe{CombiningAcuteAccent}".IndexOfOrdinal(EWithAnAcuteAccent, 1).Must().Be(-1);
}
