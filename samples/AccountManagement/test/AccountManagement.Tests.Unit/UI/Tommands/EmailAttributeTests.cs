using AccountManagement.Tapi.ValidationAttributes;
using AccountManagement.Tests.Unit.UI.Tommands.UserTommands;
using Compze.Tests.Infrastructure;
using Compze.Must;

using Compze.xUnitBDD;
using JetBrains.Annotations;

namespace AccountManagement.Tests.Unit.UI.Tommands;

public class EmailAttributeTests : UniversalTestBase
{
   [XF]
   public void IsNotValidIfEmailIsNull()
   {
      TommandValidator.ValidationFailures(new EmailValidationTommand {Email = null})
                      .Must().NotBeEmpty();
   }

   [XF]
   public void IsValidIfEmailIsEmpty()
   {
      TommandValidator.ValidationFailures(new EmailValidationTommand {Email = ""})
                      .Must().BeEmpty();
   }

   [XF]
   public void IsNotValidIfEmailIsInvalid()
   {
      TommandValidator.ValidationFailures(new EmailValidationTommand {Email = "InvalidEmail"})
                      .Must().NotBeEmpty();
   }

   class EmailValidationTommand
   {
      [Email]
      public string? Email { [UsedImplicitly] get; set; }
   }
}
