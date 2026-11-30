using Compze.Contracts.Exceptions;
using Compze.Must;
using Compze.Tessaging;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;
// ReSharper disable SuspiciousTypeConversion.Global
// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract

#pragma warning disable CA1052 //I should make an inherited class static? Really?

namespace Compze.Abstractions.Specifications.IdTypes;

public class EntityId_specification
{
   static readonly Guid TheValue = Guid.Parse("10000000-0000-0000-0000-000000000000");
   static readonly Guid AnotherValue = Guid.Parse("20000000-0000-0000-0000-000000000000");

   [XF] public void can_not_be_of_the_empty_Guid() => Invoking(() => new EntityId(Guid.Empty)).Must().Throw<ArgumentAssertionFailedException>();

   public class an_EntityId : EntityId_specification
   {
      readonly EntityId _entityId = new(TheValue);

      public class and_another_EntityId_of_the_same_value : an_EntityId
      {
         readonly EntityId _sameValue = new(TheValue);
         [XF] public void IEquatable_equals_returns_true() => _entityId.Equals(_sameValue).Must().BeTrue();
         [XF] public void Object_equals_returns_true() => Equals(_entityId, _sameValue).Must().BeTrue();
         [XF] public void equals_operator_returns_true() => (_entityId == _sameValue).Must().BeTrue();
         [XF] public void not_equals_operator_returns_false() => (_entityId != _sameValue).Must().BeFalse();
         [XF] public void their_hash_codes_are_equal() => _entityId.GetHashCode().Must().Be(_sameValue.GetHashCode());
      }

      public class and_another_EntityId_of_another_value : an_EntityId
      {
         readonly EntityId _anotherValue = new(AnotherValue);
         [XF] public void IEquatable_equals_returns_false() => _entityId.Equals(_anotherValue).Must().BeFalse();
         [XF] public void Object_equals_returns_false() => Equals(_entityId, _anotherValue).Must().BeFalse();
         [XF] public void equals_operator_returns_false() => (_entityId == _anotherValue).Must().BeFalse();
         [XF] public void not_equals_operator_returns_true() => (_entityId != _anotherValue).Must().BeTrue();
      }

      public class and_a_TessageId_of_the_same_value : an_EntityId
      {
         readonly TessageId _tessageId = new(TheValue);
         [XF] public void Object_equals_of_the_EntityId_returns_false() => _entityId.Equals((object)_tessageId).Must().BeFalse();
         [XF] public void Object_equals_of_the_TessageId_returns_false() => _tessageId.Equals((object)_entityId).Must().BeFalse();
      }

      public class and_null : an_EntityId
      {
         [XF] public void IEquatable_equals_returns_false() => _entityId.Equals(null).Must().BeFalse();
         [XF] public void Object_equals_returns_false() => Equals(_entityId, null).Must().BeFalse();
         [XF] public void equals_operator_returns_false() => (_entityId == null).Must().BeFalse();
         [XF] public void not_equals_operator_returns_true() => (_entityId != null).Must().BeTrue();
      }
   }
}
