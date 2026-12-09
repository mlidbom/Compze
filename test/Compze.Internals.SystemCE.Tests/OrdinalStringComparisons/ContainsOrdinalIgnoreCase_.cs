using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class ContainsOrdinalIgnoreCase_
{
   [XF] public void is_true_for_a_value_the_string_holds_in_another_case() =>
      "my-readme.md".ContainsOrdinalIgnoreCase("README").Must().BeTrue();

   [XF] public void is_false_for_a_value_the_string_does_not_hold_in_any_case() =>
      "my-readme.md".ContainsOrdinalIgnoreCase("READER").Must().BeFalse();

   [XF] public void is_true_in_the_Turkish_culture_too_for_a_value_with_an_uppercase_I_where_the_string_has_a_lowercase_i() =>
      InTheTurkishCulture(() => "profile.txt".ContainsOrdinalIgnoreCase("FILE")).Must().BeTrue();

   [XF] public void is_false_for_a_value_the_string_holds_only_with_a_culture_ignored_soft_hyphen_inside_it() =>
      $"my-read{SoftHyphen}me.md".ContainsOrdinalIgnoreCase("README").Must().BeFalse();
}
