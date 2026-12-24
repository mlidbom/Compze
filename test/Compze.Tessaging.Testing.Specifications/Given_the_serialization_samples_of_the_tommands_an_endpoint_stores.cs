using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.Tessaging.Testing.Specifications.TheConsumersDomain;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure.Serialization;

namespace Compze.Tessaging.Testing.Specifications;

///<summary>The serialization samples of the tommands that an endpoint stores in its inbox and outbox: an exactly-once one and an<br/>
/// at-least-once one.</summary>
public class Given_the_serialization_samples_of_the_tommands_an_endpoint_stores : IDisposable
{
   static readonly EntityId Tom = new(Guid.Parse("6b0c1d39-31cf-4d6f-9b5e-2c8a51c7e0a4"));

   readonly SampleFiles _files = new();

   ISerializationSamples CreateSamples() =>
      ISerializationSamples.FromFolder(_files.Folder, types => types.MapTypesFromAssemblyContaining<FeedTheCat>(), stores => stores.Tessaging());

   ///<summary>The consumer's specification: lists a tommand of each class, and checks the samples.</summary>
   void CheckSamples(Option<string> bowl) =>
      CreateSamples().Tessage(new FeedTheCat(Tom, "fish", bowl))
                     .Tessage(new TakeTheCatToTheVet(Tom, "a sore paw"))
                     .AssertEachReadsBack();

   string GetCheckFailureMessage(Option<string> bowl) => Invoking(() => CheckSamples(bowl)).Must().Throw<Exception>().Which.Message;

   public void Dispose()
   {
      _files.Dispose();
      GC.SuppressFinalize(this);
   }

   public class after_the_first_check_stored_them : Given_the_serialization_samples_of_the_tommands_an_endpoint_stores
   {
      public after_the_first_check_stored_them() => GetCheckFailureMessage(bowl: "blue");

      [XF] public void each_tommand_has_a_sample_in_the_folder_Tessages() =>
         _files.GetSampleNames().Must().SequenceEqual(["Tessages/FeedTheCat", "Tessages/TakeTheCatToTheVet"]);

      [XF] public void a_sample_is_known_by_its_tommands_TypeId() =>
         _files.Read("Tessages/FeedTheCat")["StoredAs"]!.GetValue<string>().Must().Be("1115f927-1497-4fdf-8c0e-c11832c11fd1, 0");

      [XF] public void a_sample_of_an_exactly_once_tommand_holds_the_json_the_endpoint_stores() =>
         _files.Read("Tessages/FeedTheCat")["Stored"]!["Food"]!.GetValue<string>().Must().Be("fish");

      [XF] public void a_sample_of_an_at_least_once_tommand_holds_the_json_the_endpoint_stores() =>
         _files.Read("Tessages/TakeTheCatToTheVet")["Stored"]!["Complaint"]!.GetValue<string>().Must().Be("a sore paw");

      [XF] public void they_read_back_as_the_check_runs_again() => CheckSamples(bowl: "blue");

      [XF] public void a_sample_stored_before_a_member_of_its_tommand_was_renamed_reads_back()
      {
         _files.Update("Tessages/FeedTheCat", sample =>
         {
            sample["SerializedDataVersions"]![typeof(FeedTheCat).Assembly.GetName().Name!] = 1;
            SampleFiles.RenameMember(sample["Stored"]!.AsObject(), "Food", "Meal");
         });

         GetCheckFailureMessage(bowl: "blue").Must().Contain("Stored new").NotContain("Don't read back").NotContain("Lost when read back");
      }

      public class and_a_sample_holds_a_member_its_tommand_no_longer_has : after_the_first_check_stored_them
      {
         readonly string _failure;

         public and_a_sample_holds_a_member_its_tommand_no_longer_has()
         {
            _files.Update("Tessages/FeedTheCat", sample => SampleFiles.RenameMember(sample["Stored"]!.AsObject(), "Food", "Fodder"));
            _failure = GetCheckFailureMessage(bowl: "blue");
         }

         [XF] public void the_check_fails_naming_the_sample_and_the_member() => _failure.Must().Contain("Don't read back").Contain("Tessages/FeedTheCat.").Contain("Fodder");

         [XF] public void it_recommends_nothing_for_json_files_which_store_no_tessage() => _failure.Must().NotContain("JSON files").NotContain("[JsonPropertyName(");
      }
   }

   [XF] public void the_check_fails_naming_a_member_that_holds_None_in_every_tommand_listed() =>
      GetCheckFailureMessage(bowl: Option.None).Must().Contain("Members no sample holds a value in").Contain("FeedTheCat.Bowl: at Bowl");

   public class when_no_tommand_is_listed : Given_the_serialization_samples_of_the_tommands_an_endpoint_stores
   {
      readonly string _failure;

      public when_no_tommand_is_listed() => _failure = Invoking(() => CreateSamples().AssertEachReadsBack()).Must().Throw<Exception>().Which.Message;

      [XF] public void the_check_fails_naming_each_tommand_class_of_the_consumers_domain() =>
         _failure.Must().Contain($"{typeof(FeedTheCat).FullName}, as a Tessage").Contain($"{typeof(TakeTheCatToTheVet).FullName}, as a Tessage");

      [XF] public void it_requires_no_value_of_Compzes_own_tommand_classes() => _failure.Must().NotContain(typeof(Remotable.ExactlyOnce.Tommand).FullName!);
   }
}
