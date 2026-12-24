using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.Serialization.Testing.Specifications.TheConsumersStores;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing.Specifications;

public class When_no_sample_is_stored_yet : Given_the_serialization_samples_of_a_consumers_stores
{
   readonly string _failure;

   public When_no_sample_is_stored_yet() => _failure = GetCheckFailureMessage();

   [XF] public void it_stores_a_sample_of_each_value_listed_in_a_folder_for_its_kind() =>
      GetStoredSampleNames().Must().SequenceEqual(["Chores/FeedTheCat", "Chores/TakeTheCatToTheVet", "Snapshots/cat"]);

   [XF] public void the_check_fails_listing_the_samples_it_stored_so_that_they_are_committed() =>
      _failure.Must().Contain("Stored new").Contain("Snapshots/cat.").Contain("Chores/FeedTheCat.");

   [XF] public void a_sample_of_a_value_listed_by_a_name_is_known_by_that_name() =>
      ReadSample("Snapshots/cat")["StoredAs"]!.GetValue<string>().Must().Be("cat");

   [XF] public void a_sample_of_a_value_listed_by_a_type_is_known_by_the_TypeId_of_that_type() =>
      ReadSample("Chores/FeedTheCat")["StoredAs"]!.GetValue<string>()
                                                  .Must().Be(new TypeMapBuilder().MapTypesFromAssemblyContaining<FeedTheCat>().Build()
                                                                                 .GetId(typeof(QueuedChore<FeedTheCat>)).CanonicalString);

   [XF] public void a_sample_holds_the_json_the_store_wrote() =>
      ReadSample("Chores/FeedTheCat")["Stored"]!["Chore"]!["Food"]!.GetValue<string>().Must().Be("fish");

   [XF] public void a_sample_records_the_serialized_data_versions_the_build_declares() =>
      ReadSample("Chores/FeedTheCat")["SerializedDataVersions"]!.ToJsonString().Must().Be($$"""{"{{typeof(FeedTheCat).Assembly.GetName().Name}}":2}""");

   public class and_the_check_runs_again : When_no_sample_is_stored_yet
   {
      [XF] public void it_passes_storing_no_more_samples()
      {
         CheckSamples();
         GetStoredSampleNames().Must().HaveCount(3);
      }
   }
}
