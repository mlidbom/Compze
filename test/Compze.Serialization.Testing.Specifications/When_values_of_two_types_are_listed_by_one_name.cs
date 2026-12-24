using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.Serialization.Testing.Specifications.TheConsumersStores;

namespace Compze.Serialization.Testing.Specifications;

public class When_values_of_two_types_are_listed_by_one_name : Given_the_serialization_samples_of_a_consumers_stores
{
   [XF] public void listing_the_second_fails_naming_both_types() =>
      Invoking(() => CreateSamples().Cat("cat", TomsSnapshot)
                                    .Add(CatStore.Instance, SampleValue.IdentifiedByName(new Toy("ball", squeak: "eek"), storedType: typeof(Toy), storedClass: typeof(Toy), "cat")))
        .Must().Throw<ArgumentException>().Which.Message.Must().Contain("stored as cat").Contain(typeof(CatSnapshot).FullName!).Contain(typeof(Toy).FullName!);
}
