using System.Text.Json.Nodes;
using Compze.Serialization.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.Testing.Specifications;

public class When_the_samples_are_stored : Given_the_serialization_samples_of_a_consumers_stores
{
   public When_the_samples_are_stored() => GetCheckFailureMessage();

   public class and_a_cats_sample_holds_its_name_under_a_member_the_snapshot_no_longer_has : When_the_samples_are_stored
   {
      readonly string _failure;

      public and_a_cats_sample_holds_its_name_under_a_member_the_snapshot_no_longer_has()
      {
         UpdateSample("Snapshots/cat", it => RenameStoredMember(it, "Name", "Nom"));
         _failure = GetCheckFailureMessage();
      }

      [XF] public void the_check_fails_naming_the_sample_and_the_member() => _failure.Must().Contain("Don't read back").Contain("Snapshots/cat.").Contain("Nom");

      [XF] public void it_recommends_the_serialized_data_declarations_for_what_a_domain_database_stores() => _failure.Must().Contain("[RenamedFrom(").Contain("[RemovedMember(");

      [XF] public void it_recommends_JsonPropertyName_for_a_snapshot_stored_in_json_files() => _failure.Must().Contain("persists in JSON files").Contain("[JsonPropertyName(");
   }

   public class and_a_tommands_sample_holds_its_food_under_a_member_the_tommand_no_longer_has : When_the_samples_are_stored
   {
      readonly string _failure;

      public and_a_tommands_sample_holds_its_food_under_a_member_the_tommand_no_longer_has()
      {
         UpdateSample("Tessages/FeedTheCat", it => RenameStoredMember(it, "Food", "Fodder"));
         _failure = GetCheckFailureMessage();
      }

      [XF] public void the_check_fails_naming_the_sample_and_the_member() => _failure.Must().Contain("Don't read back").Contain("Tessages/FeedTheCat.").Contain("Fodder");

      [XF] public void it_recommends_the_serialized_data_declarations() => _failure.Must().Contain("[RenamedFrom(").Contain("[RemovedMember(");

      [XF] public void it_recommends_nothing_for_json_files_which_store_no_tessage() => _failure.Must().NotContain("JSON files").NotContain("[JsonPropertyName(");
   }

   public class and_a_cats_sample_holds_a_member_the_snapshot_names_as_removed : When_the_samples_are_stored
   {
      readonly string _failure;

      public and_a_cats_sample_holds_a_member_the_snapshot_names_as_removed()
      {
         UpdateSample("Snapshots/cat", it => it["Stored"]!["Colour"] = "black");
         _failure = GetCheckFailureMessage();
      }

      [XF] public void the_check_reads_it_back_with_nothing_lost() => _failure.Must().NotContain("Don't read back").NotContain("Lost when read back");

      [XF] public void the_check_stores_a_sample_of_the_listed_snapshot_which_no_longer_has_the_member() => _failure.Must().Contain("Stored new").Contain("Snapshots/cat.");

      public class and_the_check_runs_again : and_a_cats_sample_holds_a_member_the_snapshot_names_as_removed
      {
         [XF] public void it_passes() => CheckSamples();
      }
   }

   public class and_a_cats_sample_holds_a_name_length_other_than_the_snapshot_computes : When_the_samples_are_stored
   {
      readonly string _failure;

      public and_a_cats_sample_holds_a_name_length_other_than_the_snapshot_computes()
      {
         UpdateSample("Snapshots/cat", it => it["Stored"]!["NameLength"] = 99);
         _failure = GetCheckFailureMessage();
      }

      [XF] public void the_check_fails_naming_what_was_lost() => _failure.Must().Contain("Lost when read back").Contain("NameLength: stored 99, read back 3");
   }

   public class and_a_tommands_sample_is_stored_as_a_type_id_that_maps_to_no_type : When_the_samples_are_stored
   {
      readonly string _failure;

      public and_a_tommands_sample_is_stored_as_a_type_id_that_maps_to_no_type()
      {
         UpdateSample("Tessages/FeedTheCat", it => it["StoredAs"] = it["StoredAs"]!.GetValue<string>().Replace(FeedTheCatTypeId, NoTypesId, StringComparison.Ordinal));
         _failure = GetCheckFailureMessage();
      }

      [XF] public void the_check_fails_naming_the_type_id() => _failure.Must().Contain("Don't read back").Contain(NoTypesId).Contain("maps to no type");

      const string FeedTheCatTypeId = "5e50e2d1-cd80-4695-9e47-962c29475543";
      const string NoTypesId = "0f4cbe5e-7d8f-4f39-9a3e-5d2b8a6c1e70";
   }

   public class and_the_cats_snapshots_are_listed_stored_under_another_name : When_the_samples_are_stored
   {
      readonly string _failure;

      public and_the_cats_snapshots_are_listed_stored_under_another_name() => _failure = GetCheckFailureMessage(catsStoredAs: "kitten");

      [XF] public void the_check_fails_as_no_snapshot_is_listed_stored_as_the_samples_name() => _failure.Must().Contain("no snapshot is listed stored as cat");
   }

   public class and_a_value_of_a_shape_no_sample_has_is_listed : When_the_samples_are_stored
   {
      readonly string _failure;

      public and_a_value_of_a_shape_no_sample_has_is_listed() =>
         _failure = GetCheckFailureMessage(listMore: it => it.Snapshot<Cat, CatSnapshot>("cat", new CatSnapshot(new(Guid.NewGuid()), "Felix", nickname: null, collar: "blue", toys: [new Toy("yarn", squeak: "eek")], favourite: new Toy("bone", squeak: "eek"), livesLeft: 7)));

      [XF] public void it_stores_a_sample_of_it_beside_the_one_stored() => GetStoredSampleNames().Count(it => it == "Snapshots/cat").Must().Be(2);

      [XF] public void the_check_fails_listing_that_sample_alone() => _failure.Must().Contain("Stored new").NotContain("Tessages/FeedTheCat.");

      [XF] public void a_member_it_leaves_without_a_value_is_guarded_by_the_sample_stored_before() => _failure.Must().NotContain("Members no sample holds a value in");
   }

   static void RenameStoredMember(JsonObject sample, string member, string renamed)
   {
      var stored = sample["Stored"]!.AsObject();
      var value = stored[member]!.DeepClone();
      stored.Remove(member);
      stored[renamed] = value;
   }
}
