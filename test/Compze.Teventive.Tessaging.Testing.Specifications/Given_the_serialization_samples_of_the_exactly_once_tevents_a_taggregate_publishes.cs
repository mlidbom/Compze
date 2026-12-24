using System.Text.Json.Nodes;
using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.Tessaging.Testing;
using Compze.Teventive.Tessaging.Testing.Specifications.TheConsumersDomain;
using Compze.Tests.Infrastructure.Serialization;
using Compze.TypeIdentifiers;

namespace Compze.Teventive.Tessaging.Testing.Specifications;

public class Given_the_serialization_samples_of_the_exactly_once_tevents_a_taggregate_publishes : IDisposable
{
   static readonly EntityId Tom = new(Guid.Parse("6b0c1d39-31cf-4d6f-9b5e-2c8a51c7e0a4"));

   readonly SampleFiles _files = new();

   ISerializationSamples CreateSamples() =>
      ISerializationSamples.FromFolder(_files.Folder, types => types.MapTypesFromAssemblyContaining<Cat>(), stores => stores.Tessaging());

   ///<summary>The consumer's specification: lists each tevent a cat publishes, and checks the samples.</summary>
   void CheckSamples() =>
      CreateSamples().Tessage<Cat>(new AnimalTevent.Born(Tom))
                     .Tessage<Cat>(new AnimalTevent.Named("Tom"))
                     .AssertEachReadsBack();

   public void Dispose()
   {
      _files.Dispose();
      GC.SuppressFinalize(this);
   }

   public class after_the_first_check_stored_them : Given_the_serialization_samples_of_the_exactly_once_tevents_a_taggregate_publishes
   {
      readonly string _failure;

      public after_the_first_check_stored_them() => _failure = Invoking(CheckSamples).Must().Throw<Exception>().Which.Message;

      [XF] public void each_tevent_has_a_sample_in_the_folder_Tessages() =>
         _files.GetSampleNames().Must().SequenceEqual(["Tessages/AnimalTevent.Born", "Tessages/AnimalTevent.Named"]);

      [XF] public void no_member_lacks_a_value() => _failure.Must().Contain("Stored new").NotContain("Members no sample holds a value in");

      [XF] public void a_sample_is_known_by_the_TypeId_of_the_wrapper_that_its_taggregate_class_publishes_the_tevent_in() =>
         _files.Read("Tessages/AnimalTevent.Named")["StoredAs"]!.GetValue<string>()
                                                               .Must().Be(new TypeMapBuilder().MapTypesFromAssemblyContaining<Cat>().Build()
                                                                                              .GetId(typeof(CatTevent<AnimalTevent.Named>)).CanonicalString);

      [XF] public void the_tevent_that_creates_the_taggregate_has_the_id_it_was_created_with_and_version_1()
      {
         ReadTevent("Tessages/AnimalTevent.Born")["TaggregateId"]!.GetValue<Guid>().Must().Be(Tom.Value);
         ReadTevent("Tessages/AnimalTevent.Born")["TaggregateVersion"]!.GetValue<int>().Must().Be(1);
      }

      [XF] public void a_later_tevent_has_a_taggregates_id_and_a_later_version()
      {
         ReadTevent("Tessages/AnimalTevent.Named")["TaggregateId"]!.GetValue<Guid>().Must().NotBe(Guid.Empty);
         ReadTevent("Tessages/AnimalTevent.Named")["TaggregateVersion"]!.GetValue<int>().Must().Be(2);
      }

      [XF] public void a_tevent_has_the_time_it_was_published() =>
         ReadTevent("Tessages/AnimalTevent.Named")["UtcTimeStamp"]!.GetValue<DateTimeOffset>().Must().Satisfy(it => it > DateTimeOffset.UtcNow.AddMinutes(-5));

      [XF] public void they_read_back_as_the_check_runs_again() => CheckSamples();

      JsonNode ReadTevent(string sample) => _files.Read(sample)["Stored"]!["Tevent"]!;
   }

   [XF] public void listing_a_tevent_that_is_not_exactly_once_is_rejected_naming_its_class_since_no_endpoint_stores_it() =>
      Invoking(() => CreateSamples().Tessage<Cat>(new LocalTevent.Happened())).Must().Throw<ArgumentException>().Which.Message.Must().Contain(typeof(LocalTevent.Happened).FullName!);
}
