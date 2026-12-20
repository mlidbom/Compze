using System.Text.Json.Nodes;
using Compze.Serialization.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.Testing.Specifications;

///<summary>Samples stored, then changed to be as a build of other serialized data versions of the consumer's domain stored them. The domain<br/>
/// is at version 2, in which it renamed <see cref="FeedTheCat.Food"/> and <see cref="IAnimalTevent.Named.Name"/>, and removed a member of<br/>
/// <see cref="CatPhoto"/>, and it migrates nothing stored before version 1.</summary>
public class When_samples_were_stored_at_other_serialized_data_versions : Given_the_serialization_samples_of_a_consumers_stores
{
   static readonly string TheDomainsAssembly = typeof(FeedTheCat).Assembly.GetName().Name!;

   public When_samples_were_stored_at_other_serialized_data_versions() => TheFailureOfTheCheck();

   public class at_version_1_before_a_member_of_each_was_renamed_or_removed : When_samples_were_stored_at_other_serialized_data_versions
   {
      readonly string _failure;

      public at_version_1_before_a_member_of_each_was_renamed_or_removed()
      {
         ChangeTheSample("Tessages/FeedTheCat", it => RenameAMember(StoredAtVersion(it, 1)["Stored"]!.AsObject(), "Food", "Meal"));
         ChangeTheSample("Tevents/AnimalTevent.Named", it => RenameAMember(StoredAtVersion(it, 1)["Stored"]!["Tevent"]!.AsObject(), "Name", "Called"));
         ChangeTheSample("Documents/CatPhoto", it => StoredAtVersion(it, 1)["Stored"]!["Width"] = 640);
         _failure = TheFailureOfTheCheck();
      }

      [XF] public void each_reads_back_with_nothing_lost() => _failure.Must().NotContain("Don't read back").NotContain("Lost when read back");

      [XF] public void the_check_stores_a_sample_of_each_value_listed_as_the_build_stores_it() =>
         _failure.Must().Contain("Stored new").Contain("Tessages/FeedTheCat.").Contain("Tevents/AnimalTevent.Named.").Contain("Documents/CatPhoto.");

      public class and_the_check_runs_again : at_version_1_before_a_member_of_each_was_renamed_or_removed
      {
         [XF] public void it_passes() => TheCheck();
      }
   }

   public class at_version_1_before_the_tommands_food_was_renamed_and_the_tommand_listed_has_no_food : When_samples_were_stored_at_other_serialized_data_versions
   {
      readonly string _failure;

      public at_version_1_before_the_tommands_food_was_renamed_and_the_tommand_listed_has_no_food()
      {
         ChangeTheSample("Tessages/FeedTheCat", it => RenameAMember(StoredAtVersion(it, 1)["Stored"]!.AsObject(), "Food", "Meal"));
         _failure = TheFailureOfTheCheck(feeding: new FeedTheCat(Tom, food: null));
      }

      [XF] public void the_food_holds_a_value_in_the_sample_under_the_name_it_was_stored_as() => _failure.Must().NotContain("Members no sample holds a value in");
   }

   public class at_no_version_which_is_below_the_minimum_the_domain_supports : When_samples_were_stored_at_other_serialized_data_versions
   {
      readonly string _failure;

      public at_no_version_which_is_below_the_minimum_the_domain_supports()
      {
         ChangeTheSample("Tessages/FeedTheCat", it => it.Remove("SerializedDataVersions"));
         _failure = TheFailureOfTheCheck();
      }

      [XF] public void the_check_fails_naming_the_sample_and_the_version_it_was_stored_at() =>
         _failure.Must().Contain("Stored at serialized data versions this build doesn't read").Contain("Tessages/FeedTheCat.").Contain($"stored at version 0 of {TheDomainsAssembly}");

      [XF] public void the_failure_names_the_minimum_and_says_to_delete_the_sample() => _failure.Must().Contain("MinimumSupportedVersion = 1").Contain("Delete the sample");
   }

   public class at_a_later_version_than_the_build_declares : When_samples_were_stored_at_other_serialized_data_versions
   {
      readonly string _failure;

      public at_a_later_version_than_the_build_declares()
      {
         ChangeTheSample("Tessages/FeedTheCat", it => StoredAtVersion(it, 3));
         _failure = TheFailureOfTheCheck();
      }

      [XF] public void the_check_fails_naming_both_versions() =>
         _failure.Must().Contain("Stored at serialized data versions this build doesn't read").Contain($"stored at version 3 of {TheDomainsAssembly}, a later version than this build declares, 2");
   }

   ///<summary><paramref name="sample"/>, recorded as stored at <paramref name="version"/> of the consumer's domain.</summary>
   static JsonObject StoredAtVersion(JsonObject sample, int version)
   {
      sample["SerializedDataVersions"] = new JsonObject { [TheDomainsAssembly] = version };
      return sample;
   }

   static void RenameAMember(JsonObject holder, string member, string renamed)
   {
      var value = holder[member]!.DeepClone();
      holder.Remove(member);
      holder[renamed] = value;
   }
}
