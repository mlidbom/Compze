using Compze.Serialization.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.Testing.Specifications;

public class When_the_cats_snapshots_are_known_by_their_classes_TypeId : Given_the_serialization_samples_of_a_consumers_stores
{
   ///<summary>The TypeId of <see cref="Cat"/>, as the type map writes it: the GUID the consumer's domain maps it to.</summary>
   const string CatsTypeId = "3bce592f-9c4a-4918-a4f2-161019d050e9, 0";

   readonly string _failure;

   public When_the_cats_snapshots_are_known_by_their_classes_TypeId() => _failure = GetCheckFailureMessage(catsStoredAs: null);

   [XF] public void the_check_fails_storing_a_sample_of_the_snapshot() => _failure.Must().Contain("Stored new").Contain("Snapshots/Cat.");

   [XF] public void the_sample_is_stored_in_a_file_named_by_the_class() => GetStoredSampleNames().Must().Contain("Snapshots/Cat");

   [XF] public void the_sample_is_known_by_the_classes_TypeId() => ReadSample("Snapshots/Cat")["StoredAs"]!.GetValue<string>().Must().Be(CatsTypeId);

   public class and_the_check_runs_again : When_the_cats_snapshots_are_known_by_their_classes_TypeId
   {
      [XF] public void it_passes() => CheckSamples(catsStoredAs: null);
   }

   public class and_the_check_then_lists_the_cats_snapshots_by_a_name : When_the_cats_snapshots_are_known_by_their_classes_TypeId
   {
      readonly string _listingByNameFailure;

      public and_the_check_then_lists_the_cats_snapshots_by_a_name() => _listingByNameFailure = GetCheckFailureMessage(catsStoredAs: "cat");

      [XF] public void the_sample_known_by_the_classes_TypeId_still_reads_back() => _listingByNameFailure.Must().NotContain("Don't read back");

      [XF] public void the_check_fails_storing_a_sample_known_by_the_name() => _listingByNameFailure.Must().Contain("Stored new").Contain("Snapshots/cat.");
   }
}
