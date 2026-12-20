using AccountManagement.Domain.Passwords;
using Compze.Tests.Infrastructure;
using Compze.Must;

using Compze.xUnitBDD;
using static Compze.Must.MustActions;


namespace AccountManagement.Tests.Unit.Passwords;


public class A_password_is_invalid_if_it : UniversalTestBase
{
   [XF] public void Is_null() => AssertPasswordCreationThrowsPolicyFailure(null!, Password.Policy.Failures.Null);
   [XF] public void Is_shorter_than_four_characters() => AssertPasswordCreationThrowsPolicyFailure("abc", Password.Policy.Failures.ShorterThanFourCharacters);
   [XF] public void Starts_with_whitespace() => AssertPasswordCreationThrowsPolicyFailure(" Pass", Password.Policy.Failures.BorderedByWhitespace);
   [XF] public void Ends_with_whitespace() => AssertPasswordCreationThrowsPolicyFailure("Pass ", Password.Policy.Failures.BorderedByWhitespace);
   [XF] public void Contains_only_lowercase_characters() => AssertPasswordCreationThrowsPolicyFailure("pass", Password.Policy.Failures.MissingUppercaseCharacter);
   [XF] public void Contains_only_uppercase_characters() => AssertPasswordCreationThrowsPolicyFailure("PASS", Password.Policy.Failures.MissingLowerCaseCharacter);

   static void AssertPasswordCreationThrowsPolicyFailure(string password, Password.Policy.Failures expectedFailure)
      // ReSharper disable once ObjectCreationAsStatement
      => Invoking(() => new Password(password))
        .Must().Throw<PasswordDoesNotMatchPolicyException>().Which
        .Failures.Must().Contain(expectedFailure);
}
