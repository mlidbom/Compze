using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.Serialization.Testing.Specifications.TheConsumersStores;

namespace Compze.Serialization.Testing.Specifications;

public class When_the_stored_classes_are_named_by_their_assembly_and_no_type_ids_are_declared : Given_the_serialization_samples_of_a_consumers_stores
{
   readonly string _failure;

   public When_the_stored_classes_are_named_by_their_assembly_and_no_type_ids_are_declared() =>
      _failure = Invoking(() => ISerializationSamples.FromFolder(SamplesFolder.FullName, [typeof(Cat).Assembly], stores => stores.CatStore().ChoreQueue())
                                                     .Cat("cat", TomsSnapshot)
                                                     .AssertEachReadsBack())
                   .Must().Throw<Exception>().Which.Message;

   [XF] public void it_stores_a_sample_of_the_snapshot_which_needs_no_type_id() => GetStoredSampleNames().Must().SequenceEqual(["Snapshots/cat"]);

   [XF] public void the_sample_records_no_serialized_data_versions_as_no_assembly_of_the_type_map_declares_one() =>
      ReadSample("Snapshots/cat").ContainsKey("SerializedDataVersions").Must().BeFalse();

   [XF] public void the_check_fails_naming_each_class_of_the_assembly_with_no_value_listed() =>
      _failure.Must().Contain(typeof(FeedTheCat).FullName!).Contain(typeof(TakeTheCatToTheVet).FullName!);
}
