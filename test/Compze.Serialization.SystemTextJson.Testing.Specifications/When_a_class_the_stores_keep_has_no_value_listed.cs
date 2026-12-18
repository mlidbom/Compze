using Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications;

public class When_a_class_the_stores_keep_has_no_value_listed : Given_the_serialization_samples_of_a_consumers_stores
{
   readonly string _failure;

   public When_a_class_the_stores_keep_has_no_value_listed() =>
      _failure = Invoking(() => TheSamples().Tessage(new FeedTheCat(new(Guid.NewGuid()), "fish")).AssertEachReadsBack()).Must().Throw<Exception>().Which.Message;

   [XF] public void the_check_fails_naming_each_class_with_no_value_listed() =>
      _failure.Must().Contain(typeof(Cat).FullName!).Contain(typeof(AnimalTevent.Born).FullName!).Contain(typeof(AnimalTevent.Named).FullName!);
}
