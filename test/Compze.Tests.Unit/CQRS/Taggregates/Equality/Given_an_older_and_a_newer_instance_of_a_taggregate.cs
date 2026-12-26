using Compze.Must;
using Compze.Abstractions;
using Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.GuidId.Domain;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

// ReSharper disable SuspiciousTypeConversion.Global
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.Equality;

///<summary>Two instances of a taggregate, such as a store's committed one and a unit of work's own copy, are equal whatever their states.</summary>
public class Given_an_older_and_a_newer_instance_of_a_taggregate
{
   readonly CompositeTaggregate _older;
   readonly CompositeTaggregate _newer;

   public Given_an_older_and_a_newer_instance_of_a_taggregate()
   {
      _newer = CompositeTaggregate.Create("taggregate", EntityId.New());
      _older = CompositeTaggregate.Empty(ContainerTaggregateDependencies.SystemClockDependencies);
      _older.RestoreFrom(_newer.TakeSnapshot());
      _newer.AddEntity("added since");
   }

   [XF] public void they_are_equal() => _older.Equals(_newer).Must().BeTrue();
   [XF] public void they_are_equal_as_objects() => _older.Equals((object)_newer).Must().BeTrue();
   [XF] public void the_equality_operator_returns_true() => (_older == _newer).Must().BeTrue();
   [XF] public void the_inequality_operator_returns_false() => (_older != _newer).Must().BeFalse();
   [XF] public void they_have_the_same_hash_code() => _older.GetHashCode().Must().Be(_newer.GetHashCode());
   [XF] public void a_set_that_contains_the_older_contains_the_newer() => new HashSet<CompositeTaggregate> { _older }.Contains(_newer).Must().BeTrue();

   public class and_another_taggregate_of_the_same_class : Given_an_older_and_a_newer_instance_of_a_taggregate
   {
      readonly CompositeTaggregate _other = CompositeTaggregate.Create("taggregate", EntityId.New());

      [XF] public void it_is_not_equal_to_them() => _other.Equals(_older).Must().BeFalse();
      [XF] public void the_equality_operator_returns_false() => (_other == _older).Must().BeFalse();
      [XF] public void the_inequality_operator_returns_true() => (_other != _older).Must().BeTrue();
   }

   public class and_a_new_taggregate_whose_created_tevent_is_not_yet_published : Given_an_older_and_a_newer_instance_of_a_taggregate
   {
      readonly CompositeTaggregate _new = CompositeTaggregate.Empty(ContainerTaggregateDependencies.SystemClockDependencies);

      [XF] public void it_equals_itself() => _new.Equals(_new).Must().BeTrue();
      [XF] public void it_is_not_equal_to_null() => _new.Equals(null).Must().BeFalse();
      [XF] public void it_is_not_equal_to_null_by_the_equality_operator() => IsNull(_new).Must().BeFalse();
      [XF] public void comparing_it_with_one_of_them_throws() => Invoking(() => _new.Equals(_older)).Must().Throw<Exception>();
      [XF] public void comparing_one_of_them_with_it_throws() => Invoking(() => _older.Equals(_new)).Must().Throw<Exception>();
      [XF] public void getting_its_hash_code_throws() => Invoking(() => _new.GetHashCode()).Must().Throw<Exception>();

      static bool IsNull(CompositeTaggregate? instance) => instance == null;
   }
}
