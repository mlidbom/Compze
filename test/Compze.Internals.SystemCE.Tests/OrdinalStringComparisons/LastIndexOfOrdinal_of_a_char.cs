using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class LastIndexOfOrdinal_of_a_char
{
   [XF] public void is_the_index_of_its_last_occurrence() =>
      "a[b][c]".LastIndexOfOrdinal('[').Must().Be(4);

   [XF] public void is_minus_one_when_the_string_does_not_hold_it() =>
      "a[b]".LastIndexOfOrdinal('{').Must().Be(-1);

   [XF] public void is_minus_one_when_the_string_holds_it_only_in_another_case() =>
      "one TWO".LastIndexOfOrdinal('t').Must().Be(-1);

   [XF] public void is_minus_one_when_the_string_holds_it_only_as_an_e_followed_by_a_combining_acute_accent() =>
      $"cafe{CombiningAcuteAccent}".LastIndexOfOrdinal(EWithAnAcuteAccent).Must().Be(-1);
}
