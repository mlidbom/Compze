using Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications;

public class When_the_stored_classes_are_named_by_their_assembly_and_no_type_ids_are_declared : Given_the_serialization_samples_of_a_consumers_stores
{
   readonly string _failure;

   public When_the_stored_classes_are_named_by_their_assembly_and_no_type_ids_are_declared() =>
      _failure = Invoking(() => ISerializationSamples.In(SamplesFolder.FullName, [typeof(Cat).Assembly])
                                                     .Snapshot<Cat, CatSnapshot>("cat", new CatSnapshot(new(Guid.NewGuid()), "Tom", nickname: null, toys: ["ball"], livesLeft: 9))
                                                     .AssertEachReadsBack())
                   .Must().Throw<Exception>().Which.Message;

   [XF] public void it_keeps_a_sample_of_the_snapshot_which_needs_no_type_id() => TheSamplesKept().Must().SequenceEqual(["Snapshots/cat"]);

   [XF] public void the_check_fails_naming_each_class_of_the_assembly_with_no_value_listed() =>
      _failure.Must().Contain(typeof(AnimalTevent.Born).FullName!).Contain(typeof(FeedTheCat).FullName!);
}
