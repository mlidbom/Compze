using AccountManagement.Tapi.ValidationAttributes;
using AccountManagement.Tests.Unit.UI.Tommands.UserTommands;
using Compze.Tests.Infrastructure;
using Compze.Must;

using Compze.xUnitBDD;
using JetBrains.Annotations;


namespace AccountManagement.Tests.Unit.UI.Tommands;


public class EntityIdAttributeTests: UniversalTestBase
{
   [XF]
   public void IsNotValidIfIdIsNull()
   {
      TommandValidator.ValidationFailures(new EntityIdValidationTommand {Id = null})
                      .Must().NotBeEmpty();
   }

   [XF]
   public void IsNotValidIfIdIsEmpty()
   {
      TommandValidator.ValidationFailures(new EntityIdValidationTommand {Id = Guid.Empty})
                      .Must().NotBeEmpty();
   }

   class EntityIdValidationTommand
   {
      [EntityId]
      public Guid? Id { [UsedImplicitly] get; set; }
   }
}
