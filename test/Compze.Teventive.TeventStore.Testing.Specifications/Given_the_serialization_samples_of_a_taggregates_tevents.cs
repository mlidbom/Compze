using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.Teventive.TeventStore.Testing.Specifications.TheConsumersDomain;
using Compze.Tests.Infrastructure.Serialization;
using Compze.TypeIdentifiers;

namespace Compze.Teventive.TeventStore.Testing.Specifications;

public class Given_the_serialization_samples_of_a_taggregates_tevents : IDisposable
{
   static readonly EntityId Tom = new(Guid.Parse("6b0c1d39-31cf-4d6f-9b5e-2c8a51c7e0a4"));

   readonly SampleFiles _files = new();

   ISerializationSamples CreateSamples() =>
      ISerializationSamples.FromFolder(_files.Folder, types => types.MapTypesFromAssemblyContaining<Cat>(), stores => stores.TeventStore());

   ///<summary>The consumer's specification: lists each tevent a cat publishes, and checks the samples.</summary>
   void CheckSamples(Option<string> nickname) =>
      CreateSamples().Tevent<Cat>(new AnimalTevent.Born(Tom))
                     .Tevent<Cat>(new AnimalTevent.Named("Tom", nickname))
                     .AssertEachReadsBack();

   string GetCheckFailureMessage(Option<string> nickname) => Invoking(() => CheckSamples(nickname)).Must().Throw<Exception>().Which.Message;

   public void Dispose()
   {
      _files.Dispose();
      GC.SuppressFinalize(this);
   }

   public class after_the_first_check_stored_them : Given_the_serialization_samples_of_a_taggregates_tevents
   {
      public after_the_first_check_stored_them() => GetCheckFailureMessage(nickname: "Tommy");

      [XF] public void each_tevent_has_a_sample_in_the_folder_Tevents_named_by_its_own_class() =>
         _files.GetSampleNames().Must().SequenceEqual(["Tevents/AnimalTevent.Born", "Tevents/AnimalTevent.Named"]);

      [XF] public void a_sample_is_known_by_the_TypeId_of_the_wrapper_that_its_taggregate_class_publishes_the_tevent_in() =>
         _files.Read("Tevents/AnimalTevent.Named")["StoredAs"]!.GetValue<string>()
                                                              .Must().Be(new TypeMapBuilder().MapTypesFromAssemblyContaining<Cat>().Build()
                                                                                             .GetId(typeof(CatTevent<AnimalTevent.Named>)).CanonicalString);

      [XF] public void a_sample_holds_the_json_the_tevent_store_stores() =>
         _files.Read("Tevents/AnimalTevent.Named")["Stored"]!["Tevent"]!["Name"]!.GetValue<string>().Must().Be("Tom");

      [XF] public void they_read_back_as_the_check_runs_again() => CheckSamples(nickname: "Tommy");

      [XF] public void a_sample_stored_before_a_member_of_its_tevent_was_renamed_reads_back()
      {
         _files.Update("Tevents/AnimalTevent.Named", sample =>
         {
            sample["SerializedDataVersions"]![typeof(Cat).Assembly.GetName().Name!] = 1;
            SampleFiles.RenameMember(sample["Stored"]!["Tevent"]!.AsObject(), "Name", "Called");
         });

         GetCheckFailureMessage(nickname: "Tommy").Must().Contain("Stored new").NotContain("Don't read back").NotContain("Lost when read back");
      }

      public class and_a_sample_holds_a_member_its_tevent_no_longer_has : after_the_first_check_stored_them
      {
         readonly string _failure;

         public and_a_sample_holds_a_member_its_tevent_no_longer_has()
         {
            _files.Update("Tevents/AnimalTevent.Named", sample => SampleFiles.RenameMember(sample["Stored"]!["Tevent"]!.AsObject(), "Name", "Label"));
            _failure = GetCheckFailureMessage(nickname: "Tommy");
         }

         [XF] public void the_check_fails_naming_the_sample_and_the_member() => _failure.Must().Contain("Don't read back").Contain("Tevents/AnimalTevent.Named.").Contain("Label");

         [XF] public void it_recommends_nothing_for_json_files_which_store_no_tevent() => _failure.Must().NotContain("JSON files").NotContain("[JsonPropertyName(");
      }
   }

   [XF] public void the_check_fails_naming_a_member_that_holds_None_in_every_tevent_listed() =>
      GetCheckFailureMessage(nickname: Option.None).Must().Contain("Members no sample holds a value in").Contain("Named.Nickname: at Tevent.Nickname");

   [XF] public void when_no_tevent_is_listed_the_check_fails_naming_each_tevent_class_of_the_consumers_domain() =>
      Invoking(() => CreateSamples().AssertEachReadsBack())
        .Must().Throw<Exception>().Which.Message.Must().Contain($"{typeof(AnimalTevent.Born).FullName}, as a Tevent").Contain($"{typeof(AnimalTevent.Named).FullName}, as a Tevent");
}
