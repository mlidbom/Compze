using System.ComponentModel;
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
   static readonly Guid FirstValue = Guid.Parse("10000000-0000-0000-0000-000000000000");
   static readonly Guid AnotherValue = Guid.Parse("20000000-0000-0000-0000-000000000000");

   [XF] public void can_not_be_of_the_empty_Guid() => Invoking(() => new EntityId(Guid.Empty)).Must().Throw<ArgumentAssertionFailedException>();

   [XF] public void Parse_throws_ArgumentNullException_for_null() =>
      Invoking(() => EntityId.Parse(null!)).Must().Throw<ArgumentNullException>();

   [XF] public void Parse_reports_non_Guid_text_in_a_FormatException() =>
      Invoking(() => EntityId.Parse("hello")).Must().Throw<FormatException>().Which.Message.Must().Contain("not a valid Guid");

   [XF] public void Parse_reports_the_empty_Guid_in_a_FormatException() =>
      Invoking(() => EntityId.Parse(Guid.Empty.ToString())).Must().Throw<FormatException>().Which.Message.Must().Contain("empty Guid");

   [XF] public void the_TypeConverter_reports_the_empty_Guid_in_a_FormatException() =>
      Invoking(() => TypeDescriptor.GetConverter(typeof(EntityId)).ConvertFromInvariantString(Guid.Empty.ToString()))
        .Must().Throw<FormatException>().Which.Message.Must().Contain("empty Guid");

   [XF] public void TryParse_returns_false_for_null() => EntityId.TryParse(null, out _).Must().BeFalse();
   [XF] public void TryParse_returns_false_for_non_Guid_text() => EntityId.TryParse("hello", out _).Must().BeFalse();
   [XF] public void TryParse_returns_false_for_the_empty_Guid() => EntityId.TryParse(Guid.Empty.ToString(), out _).Must().BeFalse();

   public class an_EntityId : EntityId_specification
   {
      readonly EntityId _entityId = new(FirstValue);

      [XF] public void Parse_round_trips_ToString() => EntityId.Parse(_entityId.ToString()).Must().Be(_entityId);

      [XF] public void TryParse_round_trips_ToString()
      {
         EntityId.TryParse(_entityId.ToString(), out var parsed).Must().BeTrue();
         parsed.Must().Be(_entityId);
      }

      [XF] public void IParsable_Parse_round_trips_ToString()
      {
         Parse<EntityId>(_entityId.ToString()).Must().Be(_entityId);

         static T Parse<T>(string text) where T : IParsable<T> => T.Parse(text, null);
      }

      public class and_another_EntityId_of_the_same_value : an_EntityId
      {
         readonly EntityId _sameValue = new(FirstValue);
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
         readonly TessageId _tessageId = new(FirstValue);
         [XF] public void Object_equals_of_the_EntityId_returns_false() => _entityId.Equals(_tessageId).Must().BeFalse();
         [XF] public void Object_equals_of_the_TessageId_returns_false() => _tessageId.Equals(_entityId).Must().BeFalse();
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
