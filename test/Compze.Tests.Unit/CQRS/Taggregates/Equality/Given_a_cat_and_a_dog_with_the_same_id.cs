using Compze.Must;
using Compze.Teventive;
using Compze.Tests.Common.Teventive;
using Compze.Tests.Unit.CQRS.Taggregates.InheritingTaggregate;
using Compze.xUnitBDD;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Unit.CQRS.Taggregates.Equality;

///<summary>Two taggregates whose classes inherit one taggregate class are compared by their actual types.</summary>
public class Given_a_cat_and_a_dog_with_the_same_id
{
   readonly AnimalTaggregate _cat = new CatTaggregate(ContainerTaggregateDependencies.SystemClockDependencies);
   readonly AnimalTaggregate _dog = new DogTaggregate(ContainerTaggregateDependencies.SystemClockDependencies);

   public Given_a_cat_and_a_dog_with_the_same_id()
   {
      var published = new PublishedTeventRecorder(_cat);
      _cat.RegisterBirth();
      ((ITaggregate)_dog).LoadFromHistory(published.All);
   }

   [XF] public void their_ids_are_equal() => _cat.Id.Must().Be(_dog.Id);
   [XF] public void the_cat_is_not_equal_to_the_dog() => _cat.Equals(_dog).Must().BeFalse();
   [XF] public void the_dog_is_not_equal_to_the_cat() => _dog.Equals(_cat).Must().BeFalse();
   [XF] public void the_equality_operator_returns_false() => (_cat == _dog).Must().BeFalse();
   [XF] public void the_inequality_operator_returns_true() => (_cat != _dog).Must().BeTrue();
}
