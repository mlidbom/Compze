using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.Tessaging.TessageTypes;

namespace Compze.Serialization.Testing.Specifications;

public class When_a_class_the_stores_persist_has_no_value_listed : Given_the_serialization_samples_of_a_consumers_stores
{
   readonly string _failure;

   public When_a_class_the_stores_persist_has_no_value_listed() =>
      _failure = Invoking(() => CreateSamples().Tessage(new FeedTheCat(new(Guid.NewGuid()), "fish")).AssertEachReadsBack()).Must().Throw<Exception>().Which.Message;

   [XF] public void the_check_fails_naming_each_class_with_no_value_listed() =>
      _failure.Must().Contain(typeof(Cat).FullName!).Contain(typeof(AnimalTevent.Born).FullName!).Contain(typeof(AnimalTevent.Named).FullName!).Contain(typeof(TakeTheCatToTheVet).FullName!);

   [XF] public void it_requires_no_value_of_Compzes_own_stored_classes() =>
      _failure.Must().NotContain(typeof(Remotable.ExactlyOnce.Tommand).FullName!);
}
