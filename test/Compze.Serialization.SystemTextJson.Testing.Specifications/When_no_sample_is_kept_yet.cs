using Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications;

public class When_no_sample_is_kept_yet : Given_the_serialization_samples_of_a_consumers_stores
{
   readonly string _failure;

   public When_no_sample_is_kept_yet() => _failure = TheFailureOfTheCheck();

   [XF] public void it_keeps_a_sample_of_each_value_listed_in_a_folder_for_its_kind() =>
      TheSamplesKept().Must().SequenceEqual(["Documents/CatPhoto", "Snapshots/cat", "Tessages/FeedTheCat", "Tevents/AnimalTevent.Born", "Tevents/AnimalTevent.Named"]);

   [XF] public void the_check_fails_listing_the_samples_it_kept_so_that_they_are_committed() =>
      _failure.Must().Contain("Kept new").Contain("Snapshots/cat.").Contain("Tessages/FeedTheCat.");

   [XF] public void a_snapshot_is_kept_under_the_name_its_class_is_stored_under() =>
      TheSample("Snapshots/cat")["StoredAs"]!.GetValue<string>().Must().Be("cat");

   [XF] public void a_tevent_is_kept_wrapped_as_its_taggregate_class_publishes_it() =>
      TheSample("Tevents/AnimalTevent.Named")["StoredAs"]!.GetValue<string>()
                                                         .Must().Be(new TypeMapBuilder().MapTypesFromAssemblyContaining<FeedTheCat>().Build()
                                                                                       .GetId(typeof(CatTevent<AnimalTevent.Named>)).CanonicalString);

   [XF] public void a_sample_holds_the_json_the_store_wrote() =>
      TheSample("Tessages/FeedTheCat")["Stored"]!["Food"]!.GetValue<string>().Must().Be("fish");

   public class and_the_check_runs_again : When_no_sample_is_kept_yet
   {
      [XF] public void it_passes_keeping_no_more_samples()
      {
         TheCheck();
         TheSamplesKept().Must().HaveCount(5);
      }
   }
}
