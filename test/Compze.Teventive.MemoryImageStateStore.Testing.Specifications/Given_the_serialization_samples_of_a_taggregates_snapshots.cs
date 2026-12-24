using Compze.Abstractions;
using Compze.Serialization.Testing;
using Compze.Teventive.MemoryImageStateStore.Testing.Specifications.TheConsumersDomain;
using Compze.Tests.Infrastructure.Serialization;

namespace Compze.Teventive.MemoryImageStateStore.Testing.Specifications;

public class Given_the_serialization_samples_of_a_taggregates_snapshots : IDisposable
{
   static readonly EntityId Tom = new(Guid.Parse("6b0c1d39-31cf-4d6f-9b5e-2c8a51c7e0a4"));

   readonly SampleFiles _files = new();

   ISerializationSamples CreateSamples() =>
      ISerializationSamples.FromFolder(_files.Folder, types => types.MapTypesFromAssemblyContaining<Cat>(), stores => stores.MemoryImageStateStore());

   ///<summary>The consumer's specification: lists a cat's snapshot, stored as <c>cat</c>, and checks the samples.</summary>
   void CheckSamples(Option<string> collar) => CreateSamples().Snapshot<Cat, CatSnapshot>("cat", new CatSnapshot(Tom, "Tom", collar)).AssertEachReadsBack();

   string GetCheckFailureMessage(Option<string> collar) => Invoking(() => CheckSamples(collar)).Must().Throw<Exception>().Which.Message;

   public void Dispose()
   {
      _files.Dispose();
      GC.SuppressFinalize(this);
   }

   public class after_the_first_check_stored_them : Given_the_serialization_samples_of_a_taggregates_snapshots
   {
      public after_the_first_check_stored_them() => GetCheckFailureMessage(collar: "red");

      [XF] public void the_snapshot_has_a_sample_in_the_folder_Snapshots_named_as_its_class_is_stored() => _files.GetSampleNames().Must().SequenceEqual(["Snapshots/cat"]);

      [XF] public void the_sample_is_known_by_the_name_its_class_is_stored_under() => _files.Read("Snapshots/cat")["StoredAs"]!.GetValue<string>().Must().Be("cat");

      [XF] public void the_sample_holds_the_json_the_store_persists() => _files.Read("Snapshots/cat")["Stored"]!["Name"]!.GetValue<string>().Must().Be("Tom");

      [XF] public void it_reads_back_as_the_check_runs_again() => CheckSamples(collar: "red");

      [XF] public void a_sample_stored_before_a_member_of_the_snapshot_was_renamed_reads_back()
      {
         _files.Update("Snapshots/cat", sample =>
         {
            sample["SerializedDataVersions"]![typeof(Cat).Assembly.GetName().Name!] = 1;
            SampleFiles.RenameMember(sample["Stored"]!.AsObject(), "Name", "Called");
         });

         GetCheckFailureMessage(collar: "red").Must().Contain("Stored new").NotContain("Don't read back").NotContain("Lost when read back");
      }

      public class and_the_sample_holds_a_member_the_snapshot_no_longer_has : after_the_first_check_stored_them
      {
         readonly string _failure;

         public and_the_sample_holds_a_member_the_snapshot_no_longer_has()
         {
            _files.Update("Snapshots/cat", sample => SampleFiles.RenameMember(sample["Stored"]!.AsObject(), "Name", "Label"));
            _failure = GetCheckFailureMessage(collar: "red");
         }

         [XF] public void the_check_fails_naming_the_sample_and_the_member() => _failure.Must().Contain("Don't read back").Contain("Snapshots/cat.").Contain("Label");

         [XF] public void it_recommends_JsonPropertyName_and_RemovedMembers_for_a_snapshot_persisted_in_json_files() =>
            _failure.Must().Contain("persists in JSON files").Contain("[JsonPropertyName(").Contain("[RemovedMembers(");
      }
   }

   public class when_the_snapshot_is_listed_by_its_classes_TypeId : Given_the_serialization_samples_of_a_taggregates_snapshots
   {
      void CheckSamples() => CreateSamples().Snapshot<Cat, CatSnapshot>(new CatSnapshot(Tom, "Tom", collar: "red")).AssertEachReadsBack();

      public when_the_snapshot_is_listed_by_its_classes_TypeId() => Invoking(CheckSamples).Must().Throw<Exception>();

      [XF] public void the_sample_is_known_by_that_TypeId_in_a_file_named_by_the_class() => _files.Read("Snapshots/Cat")["StoredAs"]!.GetValue<string>().Must().Be("b7b3f665-47cf-4ab8-9a7d-c1a5fe3c9e38, 0");

      [XF] public void it_reads_back_as_the_check_runs_again() => CheckSamples();
   }

   [XF] public void the_check_fails_naming_a_member_that_holds_None_in_every_snapshot_listed() =>
      GetCheckFailureMessage(collar: Option.None).Must().Contain("Members no sample holds a value in").Contain("CatSnapshot.Collar: at Collar");

   [XF] public void when_no_snapshot_is_listed_the_check_fails_naming_each_snapshotable_class_of_the_consumers_domain() =>
      Invoking(() => CreateSamples().AssertEachReadsBack()).Must().Throw<Exception>().Which.Message.Must().Contain($"{typeof(Cat).FullName}, as a Snapshot");
}
