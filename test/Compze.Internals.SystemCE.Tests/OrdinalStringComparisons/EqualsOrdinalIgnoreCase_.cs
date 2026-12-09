using static Compze.Internals.SystemCE.Tests.OrdinalStringComparisons.WhereCultureSensitiveComparisonsDiffer;

namespace Compze.Internals.SystemCE.Tests.OrdinalStringComparisons;

public class EqualsOrdinalIgnoreCase_
{
   [XF] public void strings_that_differ_only_in_case_are_equal() =>
      "ReadMe.md".EqualsOrdinalIgnoreCase("README.MD").Must().BeTrue();

   [XF] public void strings_that_differ_in_more_than_case_are_not_equal() =>
      "ReadMe.md".EqualsOrdinalIgnoreCase("ReadMe.txt").Must().BeFalse();

   [XF] public void a_lowercase_i_and_an_uppercase_I_are_equal_in_the_Turkish_culture_too() =>
      InTheTurkishCulture(() => "file".EqualsOrdinalIgnoreCase("FILE")).Must().BeTrue();

   [XF] public void a_string_and_the_same_string_with_a_culture_ignored_soft_hyphen_in_it_are_not_equal() =>
      "readme".EqualsOrdinalIgnoreCase($"read{SoftHyphen}me").Must().BeFalse();

   [XF] public void two_nulls_are_equal() =>
      ((string?)null).EqualsOrdinalIgnoreCase(null).Must().BeTrue();

   [XF] public void a_null_and_a_string_are_not_equal() =>
      ((string?)null).EqualsOrdinalIgnoreCase("readme").Must().BeFalse();

   [XF] public void a_string_and_a_null_are_not_equal() =>
      "readme".EqualsOrdinalIgnoreCase(null).Must().BeFalse();
}
