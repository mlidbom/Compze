using Compze.Serialization.Testing.Specifications.TheConsumersDomain;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing.Specifications;

public class When_no_sample_is_stored_yet : Given_the_serialization_samples_of_a_consumers_stores
{
   readonly string _failure;

   public When_no_sample_is_stored_yet() => _failure = GetCheckFailureMessage();

   [XF] public void it_stores_a_sample_of_each_value_listed_in_a_folder_for_its_kind() =>
      GetStoredSampleNames().Must().SequenceEqual(["Documents/CatPhoto", "Snapshots/cat", "Tessages/FeedTheCat", "Tessages/TakeTheCatToTheVet", "Tevents/AnimalTevent.Born", "Tevents/AnimalTevent.Named"]);

   [XF] public void the_check_fails_listing_the_samples_it_stored_so_that_they_are_committed() =>
      _failure.Must().Contain("Stored new").Contain("Snapshots/cat.").Contain("Tessages/FeedTheCat.");

   [XF] public void a_snapshot_s_sample_is_known_by_the_name_its_class_is_stored_under() =>
      ReadSample("Snapshots/cat")["StoredAs"]!.GetValue<string>().Must().Be("cat");

   [XF] public void a_tevent_is_stored_wrapped_as_its_taggregate_class_publishes_it() =>
      ReadSample("Tevents/AnimalTevent.Named")["StoredAs"]!.GetValue<string>()
                                                         .Must().Be(new TypeMapBuilder().MapTypesFromAssemblyContaining<FeedTheCat>().Build()
                                                                                       .GetId(typeof(CatTevent<AnimalTevent.Named>)).CanonicalString);

   [XF] public void a_sample_holds_the_json_the_store_wrote() =>
      ReadSample("Tessages/FeedTheCat")["Stored"]!["Food"]!.GetValue<string>().Must().Be("fish");

   [XF] public void an_at_least_once_tommand_s_sample_holds_the_json_the_store_wrote() =>
      ReadSample("Tessages/TakeTheCatToTheVet")["Stored"]!["Complaint"]!.GetValue<string>().Must().Be("a sore paw");

   [XF] public void a_sample_records_the_serialized_data_versions_the_build_declares() =>
      ReadSample("Tessages/FeedTheCat")["SerializedDataVersions"]!.ToJsonString().Must().Be($$"""{"{{typeof(FeedTheCat).Assembly.GetName().Name}}":2}""");

   public class and_the_check_runs_again : When_no_sample_is_stored_yet
   {
      [XF] public void it_passes_storing_no_more_samples()
      {
         CheckSamples();
         GetStoredSampleNames().Must().HaveCount(6);
      }
   }
}
