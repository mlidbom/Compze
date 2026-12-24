using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.Tessaging.Testing.Specifications.TheConsumersDomain;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure.Serialization;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Testing.Specifications;

///<summary>The serialization samples of the tessages that an endpoint stores in its inbox and outbox: an exactly-once tommand, an<br/>
/// at-least-once tommand, and an exactly-once tevent.</summary>
public class Given_the_serialization_samples_of_the_tessages_an_endpoint_stores : IDisposable
{
   static readonly EntityId Tom = new(Guid.Parse("6b0c1d39-31cf-4d6f-9b5e-2c8a51c7e0a4"));

   readonly SampleFiles _files = new();

   ISerializationSamples CreateSamples() =>
      ISerializationSamples.FromFolder(_files.Folder, types => types.MapTypesFromAssemblyContaining<FeedTheCat>(), stores => stores.Tessaging());

   ///<summary>The consumer's specification: lists a tessage of each class, and checks the samples.</summary>
   void CheckSamples(Option<string> bowl) =>
      CreateSamples().Tessage(new FeedTheCat(Tom, "fish", bowl))
                     .Tessage(new TakeTheCatToTheVet(Tom, "a sore paw"))
                     .Tessage(new CatFed("fish"))
                     .AssertEachReadsBack();

   string GetCheckFailureMessage(Option<string> bowl) => Invoking(() => CheckSamples(bowl)).Must().Throw<Exception>().Which.Message;

   static string GetTypeId(Type type) =>
      new TypeMapBuilder().MapTypesFromAssemblyContaining<CatFed>().MapTypesFromAssemblyContaining<IExactlyOnceTevent>().Build().GetId(type).CanonicalString;

   public void Dispose()
   {
      _files.Dispose();
      GC.SuppressFinalize(this);
   }

   public class after_the_first_check_stored_them : Given_the_serialization_samples_of_the_tessages_an_endpoint_stores
   {
      public after_the_first_check_stored_them() => GetCheckFailureMessage(bowl: "blue");

      [XF] public void each_tessage_has_a_sample_in_the_folder_Tessages() =>
         _files.GetSampleNames().Must().SequenceEqual(["Tessages/CatFed", "Tessages/FeedTheCat", "Tessages/TakeTheCatToTheVet"]);

      [XF] public void a_tommands_sample_is_known_by_its_TypeId() =>
         _files.Read("Tessages/FeedTheCat")["StoredAs"]!.GetValue<string>().Must().Be("1115f927-1497-4fdf-8c0e-c11832c11fd1, 0");

      [XF] public void a_sample_of_an_exactly_once_tommand_holds_the_json_the_endpoint_stores() =>
         _files.Read("Tessages/FeedTheCat")["Stored"]!["Food"]!.GetValue<string>().Must().Be("fish");

      [XF] public void a_sample_of_an_at_least_once_tommand_holds_the_json_the_endpoint_stores() =>
         _files.Read("Tessages/TakeTheCatToTheVet")["Stored"]!["Complaint"]!.GetValue<string>().Must().Be("a sore paw");

      [XF] public void a_tevents_sample_holds_it_in_the_wrapper_that_publishing_wraps_it_in() =>
         _files.Read("Tessages/CatFed")["Stored"]!["Tevent"]!["Food"]!.GetValue<string>().Must().Be("fish");

      [XF] public void a_tevents_sample_is_known_by_the_TypeId_of_that_wrapper() =>
         _files.Read("Tessages/CatFed")["StoredAs"]!.GetValue<string>().Must().Be(GetTypeId(typeof(PublisherTevent<CatFed>)));

      [XF] public void a_tevents_sample_stored_without_a_wrapper_as_earlier_versions_of_Compze_stored_it_reads_back()
      {
         _files.Update("Tessages/CatFed", sample =>
         {
            sample["StoredAs"] = GetTypeId(typeof(CatFed));
            sample["Stored"] = sample["Stored"]!["Tevent"]!.DeepClone();
         });

         GetCheckFailureMessage(bowl: "blue").Must().Contain("Stored new").NotContain("Don't read back").NotContain("Lost when read back");
      }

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

   [XF] public void a_tevent_listed_in_its_publishers_own_wrapper_has_a_sample_in_that_wrapper()
   {
      Invoking(() => CreateSamples().Tessage(new FeedingAppTevent<CatFed>(new CatFed("fish"))).AssertEachReadsBack()).Must().Throw<Exception>();
      _files.Read("Tessages/CatFed")["StoredAs"]!.GetValue<string>().Must().Be(GetTypeId(typeof(FeedingAppTevent<CatFed>)));
   }

   public class when_no_tessage_is_listed : Given_the_serialization_samples_of_the_tessages_an_endpoint_stores
   {
      readonly string _failure;

      public when_no_tessage_is_listed() => _failure = Invoking(() => CreateSamples().AssertEachReadsBack()).Must().Throw<Exception>().Which.Message;

      [XF] public void the_check_fails_naming_each_tessage_class_of_the_consumers_domain() =>
         _failure.Must().Contain($"{typeof(FeedTheCat).FullName}, as a Tessage").Contain($"{typeof(TakeTheCatToTheVet).FullName}, as a Tessage").Contain($"{typeof(CatFed).FullName}, as a Tessage");

      [XF] public void it_requires_no_value_of_a_wrapper() => _failure.Must().NotContain("FeedingAppTevent");

      [XF] public void it_requires_no_value_of_Compzes_own_tommand_classes() => _failure.Must().NotContain(typeof(Remotable.ExactlyOnce.Tommand).FullName!);
   }
}
