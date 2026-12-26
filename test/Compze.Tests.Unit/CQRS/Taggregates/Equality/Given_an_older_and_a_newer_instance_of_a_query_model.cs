using Compze.Abstractions;
using Compze.Must;
using Compze.SystemBX.ReactiveBX;
using Compze.Teventive;
using Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.GuidId.Domain;
using Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.GuidId.Domain.Tevents;
using Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.GuidId.QueryModels;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

// ReSharper disable SuspiciousTypeConversion.Global
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.Equality;

///<summary>Two query models of one taggregate, which has renamed its entity since the older was built.</summary>
public class Given_an_older_and_a_newer_instance_of_a_query_model
{
   readonly CompositeTaggregate _taggregate = new(ContainerTaggregateDependencies.SystemClockDependencies);
   readonly RootQueryModel _older = new();
   readonly RootQueryModel _newer = new();

   public Given_an_older_and_a_newer_instance_of_a_query_model()
   {
      var tevents = ((ITaggregate<ICompositeTaggregateTevent>)_taggregate).TeventStream;
      tevents.Subscribe(_newer.ApplyTevent);
      using(tevents.Subscribe(_older.ApplyTevent))
      {
         _taggregate.PublishCreated("taggregate", EntityId.New());
         _taggregate.AddEntity("entity");
      }

      _taggregate.Entities.Single().Rename("renamed since");
   }

   [XF] public void they_are_equal() => _older.Equals(_newer).Must().BeTrue();
   [XF] public void the_equality_operator_returns_true() => (_older == _newer).Must().BeTrue();
   [XF] public void they_have_the_same_hash_code() => _older.GetHashCode().Must().Be(_newer.GetHashCode());
   [XF] public void neither_is_equal_to_the_taggregate_which_has_the_same_id() => _newer.Equals(_taggregate).Must().BeFalse();

   public class the_two_instances_of_its_entity : Given_an_older_and_a_newer_instance_of_a_query_model
   {
      readonly Entity _olderEntity;
      readonly Entity _newerEntity;

      public the_two_instances_of_its_entity()
      {
         _olderEntity = _older.Entities.Single();
         _newerEntity = _newer.Entities.Single();
      }

      [XF] public void are_equal() => _olderEntity.Equals(_newerEntity).Must().BeTrue();
      [XF] public void are_equal_as_objects() => _olderEntity.Equals((object)_newerEntity).Must().BeTrue();
      [XF] public void are_equal_by_the_equality_operator() => (_olderEntity == _newerEntity).Must().BeTrue();
      [XF] public void are_not_unequal_by_the_inequality_operator() => (_olderEntity != _newerEntity).Must().BeFalse();
      [XF] public void have_the_same_hash_code() => _olderEntity.GetHashCode().Must().Be(_newerEntity.GetHashCode());
      [XF] public void are_one_to_a_set() => new HashSet<Entity> { _olderEntity }.Contains(_newerEntity).Must().BeTrue();
      [XF] public void are_not_equal_to_the_taggregates_tentity_which_has_the_same_id() => _newerEntity.Equals(_taggregate.Entities.Single()).Must().BeFalse();

      public class and_another_entity_of_the_same_class : the_two_instances_of_its_entity
      {
         readonly Entity _other;

         public and_another_entity_of_the_same_class()
         {
            _taggregate.AddEntity("entity");
            _other = _newer.Entities.InCreationOrder[1];
         }

         [XF] public void it_is_not_equal_to_them() => _other.Equals(_olderEntity).Must().BeFalse();
         [XF] public void the_equality_operator_returns_false() => (_other == _olderEntity).Must().BeFalse();
         [XF] public void the_inequality_operator_returns_true() => (_other != _olderEntity).Must().BeTrue();
      }

      public class and_a_new_entity_that_no_created_tevent_has_reached : the_two_instances_of_its_entity
      {
         readonly Entity _new = new();

         [XF] public void it_equals_itself() => _new.Equals(_new).Must().BeTrue();
         [XF] public void it_is_not_equal_to_null() => _new.Equals(null).Must().BeFalse();
         [XF] public void it_is_not_equal_to_null_by_the_equality_operator() => IsNull(_new).Must().BeFalse();
         [XF] public void comparing_it_with_one_of_them_throws() => Invoking(() => _new.Equals(_newerEntity)).Must().Throw<Exception>();
         [XF] public void comparing_one_of_them_with_it_throws() => Invoking(() => _newerEntity.Equals(_new)).Must().Throw<Exception>();
         [XF] public void getting_its_hash_code_throws() => Invoking(() => _new.GetHashCode()).Must().Throw<Exception>();

         static bool IsNull(Entity? instance) => instance == null;
      }

      public class and_an_entity_whose_class_overrides_Equals_to_return_true_for_every_entity : the_two_instances_of_its_entity
      {
         readonly Entity _overriding = new EntityEqualToEveryOther();

         [XF] public void it_is_equal_to_them() => _overriding.Equals(_newerEntity).Must().BeTrue();
         [XF] public void it_is_equal_to_them_by_the_equality_operator() => (_overriding == _newerEntity).Must().BeTrue();
         [XF] public void it_is_not_unequal_to_them_by_the_inequality_operator() => (_overriding != _newerEntity).Must().BeFalse();

         class EntityEqualToEveryOther : Entity
         {
            static readonly TeventRouting<EntityEqualToEveryOther, ICompositeTaggregateTevent.Entity> OwnAppliers = Appliers.Extend<EntityEqualToEveryOther>(_ => {});
            protected override TeventRouting TeventAppliers => OwnAppliers;

            public override bool Equals(object? obj) => obj is Entity;
            public override int GetHashCode() => 0;
         }
      }
   }
}
