using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.Serialization.Testing.Specifications.TheConsumersStores;

namespace Compze.Serialization.Testing.Specifications;

public class When_a_class_the_stores_persist_has_no_value_listed : Given_the_serialization_samples_of_a_consumers_stores
{
   [XF] public void the_check_fails_naming_each_class_with_no_value_listed() =>
      Invoking(() => CreateSamples().Chore(FeedingTomFish).AssertEachReadsBack())
        .Must().Throw<Exception>().Which.Message.Must().Contain($"{typeof(Cat).FullName}, as a Snapshot").Contain($"{typeof(TakeTheCatToTheVet).FullName}, as a Chore").NotContain($"{typeof(FeedTheCat).FullName}, as a");

   [XF] public void no_value_is_required_of_a_class_in_an_assembly_that_a_store_itself_requires_mapped() =>
      Invoking(() => CreateSamplesOf(stores => stores.Add(ChoreQueue.WithChoresOfItsOwn)).Chore(FeedingTomFish).AssertEachReadsBack())
        .Must().Throw<Exception>().Which.Message.Must().Contain("Stored new").NotContain("with no value listed");
}
