using Compze.Abstractions;
using Compze.Must;
using Compze.Teventive;
using Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.GuidId.Domain;
using Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.GuidId.Domain.Tevents;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

// ReSharper disable SuspiciousTypeConversion.Global
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.Equality;

///<summary>The tentity in two instances of its taggregate, renamed in the newer.</summary>
public class Given_an_older_and_a_newer_instance_of_a_tentity
{
   readonly CompositeTaggregate _taggregate = CompositeTaggregate.Create("taggregate", EntityId.New());
   readonly RemovableEntity _older;
   readonly RemovableEntity _newer;

   public Given_an_older_and_a_newer_instance_of_a_tentity()
   {
      _newer = _taggregate.AddEntity("tentity");
      var olderTaggregate = CompositeTaggregate.Empty(ContainerTaggregateDependencies.SystemClockDependencies);
      olderTaggregate.RestoreFrom(_taggregate.TakeSnapshot());
      _older = olderTaggregate.Entities.Single();
      _newer.Rename("renamed since");
   }

   [XF] public void they_are_equal() => _older.Equals(_newer).Must().BeTrue();
   [XF] public void they_are_equal_as_objects() => _older.Equals((object)_newer).Must().BeTrue();
   [XF] public void the_equality_operator_returns_true() => (_older == _newer).Must().BeTrue();
   [XF] public void the_inequality_operator_returns_false() => (_older != _newer).Must().BeFalse();
   [XF] public void they_have_the_same_hash_code() => _older.GetHashCode().Must().Be(_newer.GetHashCode());
   [XF] public void a_set_that_contains_the_older_contains_the_newer() => new HashSet<RemovableEntity> { _older }.Contains(_newer).Must().BeTrue();

   public class and_another_tentity_of_the_same_class : Given_an_older_and_a_newer_instance_of_a_tentity
   {
      readonly RemovableEntity _other;
      public and_another_tentity_of_the_same_class() => _other = _taggregate.AddEntity("tentity");

      [XF] public void it_is_not_equal_to_them() => _other.Equals(_older).Must().BeFalse();
      [XF] public void the_equality_operator_returns_false() => (_other == _older).Must().BeFalse();
      [XF] public void the_inequality_operator_returns_true() => (_other != _older).Must().BeTrue();
   }

   public class and_a_tentity_of_another_class_with_the_same_id : Given_an_older_and_a_newer_instance_of_a_tentity
   {
      readonly RemovableEntity.RemovableNestedEntity _nested;
      public and_a_tentity_of_another_class_with_the_same_id() => _nested = _newer.AddEntity("nested", _newer.Id);

      [XF] public void it_is_not_equal_to_them() => _nested.Equals(_newer).Must().BeFalse();
      [XF] public void they_are_not_equal_to_it() => _newer.Equals(_nested).Must().BeFalse();
   }

   public class and_a_new_tentity_that_no_created_tevent_has_reached : Given_an_older_and_a_newer_instance_of_a_tentity
   {
      readonly RemovableEntity _new;
      public and_a_new_tentity_that_no_created_tevent_has_reached() => _new = new RemovableEntity(_taggregate);

      [XF] public void it_equals_itself() => _new.Equals(_new).Must().BeTrue();
      [XF] public void it_is_not_equal_to_null() => _new.Equals(null).Must().BeFalse();
      [XF] public void it_is_not_equal_to_null_by_the_equality_operator() => IsNull(_new).Must().BeFalse();
      [XF] public void comparing_it_with_one_of_them_throws() => Invoking(() => _new.Equals(_newer)).Must().Throw<Exception>();
      [XF] public void comparing_one_of_them_with_it_throws() => Invoking(() => _newer.Equals(_new)).Must().Throw<Exception>();
      [XF] public void getting_its_hash_code_throws() => Invoking(() => _new.GetHashCode()).Must().Throw<Exception>();

      static bool IsNull(RemovableEntity? instance) => instance == null;
   }

   public class and_a_tentity_whose_class_overrides_Equals_to_return_true_for_every_tentity : Given_an_older_and_a_newer_instance_of_a_tentity
   {
      readonly RemovableEntity _overriding;
      public and_a_tentity_whose_class_overrides_Equals_to_return_true_for_every_tentity() => _overriding = new TentityEqualToEveryOther(_taggregate);

      [XF] public void it_is_equal_to_them() => _overriding.Equals(_newer).Must().BeTrue();
      [XF] public void it_is_equal_to_them_by_the_equality_operator() => (_overriding == _newer).Must().BeTrue();
      [XF] public void it_is_not_unequal_to_them_by_the_inequality_operator() => (_overriding != _newer).Must().BeFalse();

      class TentityEqualToEveryOther(CompositeTaggregate taggregate) : RemovableEntity(taggregate)
      {
         static readonly TeventRouting<TentityEqualToEveryOther, ICompositeTaggregateTevent.Entity> OwnAppliers = Appliers.Extend<TentityEqualToEveryOther>(_ => {});
         protected override TeventRouting TeventAppliers => OwnAppliers;

         public override bool Equals(object? obj) => obj is RemovableEntity;
         public override int GetHashCode() => 0;
      }
   }
}
