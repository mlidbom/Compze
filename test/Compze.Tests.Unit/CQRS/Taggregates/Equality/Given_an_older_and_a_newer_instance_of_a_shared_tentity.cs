using Compze.Must;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses.Shared;
using Compze.Tests.Unit.CQRS.Taggregates.SharedTomponents;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.Equality;

///<summary>The checklist item in two instances of its project, completed in the newer.</summary>
public class Given_an_older_and_a_newer_instance_of_a_shared_tentity
{
   readonly ProjectTaggregate _project = ProjectTaggregate.Create();
   readonly ChecklistItem _older;
   readonly ChecklistItem _newer;

   public Given_an_older_and_a_newer_instance_of_a_shared_tentity()
   {
      _newer = _project.AddChecklistItem("Specify");
      var olderProject = ProjectTaggregate.Empty(ContainerTaggregateDependencies.SystemClockDependencies);
      olderProject.RestoreFrom(_project.TakeSnapshot());
      _older = olderProject.Checklist.Single();
      _newer.Complete();
   }

   [XF] public void they_are_equal() => _older.Equals(_newer).Must().BeTrue();
   [XF] public void they_are_equal_as_objects() => _older.Equals((object)_newer).Must().BeTrue();
   [XF] public void the_equality_operator_returns_true() => (_older == _newer).Must().BeTrue();
   [XF] public void the_inequality_operator_returns_false() => (_older != _newer).Must().BeFalse();
   [XF] public void they_have_the_same_hash_code() => _older.GetHashCode().Must().Be(_newer.GetHashCode());
   [XF] public void a_set_that_contains_the_older_contains_the_newer() => new HashSet<ChecklistItem> { _older }.Contains(_newer).Must().BeTrue();

   public class and_another_shared_tentity_of_the_same_class : Given_an_older_and_a_newer_instance_of_a_shared_tentity
   {
      readonly ChecklistItem _other;
      public and_another_shared_tentity_of_the_same_class() => _other = _project.AddChecklistItem("Specify");

      [XF] public void it_is_not_equal_to_them() => _other.Equals(_older).Must().BeFalse();
      [XF] public void the_equality_operator_returns_false() => (_other == _older).Must().BeFalse();
      [XF] public void the_inequality_operator_returns_true() => (_other != _older).Must().BeTrue();
   }

   public class and_a_new_shared_tentity_that_no_created_tevent_has_reached : Given_an_older_and_a_newer_instance_of_a_shared_tentity
   {
      readonly ChecklistItem _new;
      public and_a_new_shared_tentity_that_no_created_tevent_has_reached() => _new = new ChecklistItem(_project.Checklist);

      [XF] public void it_equals_itself() => _new.Equals(_new).Must().BeTrue();
      [XF] public void it_is_not_equal_to_null() => _new.Equals(null).Must().BeFalse();
      [XF] public void it_is_not_equal_to_null_by_the_equality_operator() => IsNull(_new).Must().BeFalse();
      [XF] public void comparing_it_with_one_of_them_throws() => Invoking(() => _new.Equals(_newer)).Must().Throw<Exception>();
      [XF] public void comparing_one_of_them_with_it_throws() => Invoking(() => _newer.Equals(_new)).Must().Throw<Exception>();
      [XF] public void getting_its_hash_code_throws() => Invoking(() => _new.GetHashCode()).Must().Throw<Exception>();

      static bool IsNull(ChecklistItem? instance) => instance == null;
   }

   public class and_a_shared_tentity_whose_class_overrides_Equals_to_return_true_for_every_checklist_item : Given_an_older_and_a_newer_instance_of_a_shared_tentity
   {
      readonly ChecklistItem _overriding;
      public and_a_shared_tentity_whose_class_overrides_Equals_to_return_true_for_every_checklist_item() => _overriding = new ChecklistItemEqualToEveryOther(_project.Checklist);

      [XF] public void it_is_equal_to_them() => _overriding.Equals(_newer).Must().BeTrue();
      [XF] public void it_is_equal_to_them_by_the_equality_operator() => (_overriding == _newer).Must().BeTrue();
      [XF] public void it_is_not_unequal_to_them_by_the_inequality_operator() => (_overriding != _newer).Must().BeFalse();

      class ChecklistItemEqualToEveryOther(SharedTentityCollection<ChecklistItem, IChecklistItemTevent, IChecklistItemTevent.Added> checklist) : ChecklistItem(checklist)
      {
         static readonly TeventRouting<ChecklistItemEqualToEveryOther, IChecklistItemTevent> OwnAppliers = Appliers.Extend<ChecklistItemEqualToEveryOther>(_ => {});
         protected override TeventRouting TeventAppliers => OwnAppliers;

         public override bool Equals(object? obj) => obj is ChecklistItem;
         public override int GetHashCode() => 0;
      }
   }
}
