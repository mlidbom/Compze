using Compze.Abstractions;
using Compze.DocumentDb.Testing.Specifications.TheConsumersDomain;
using Compze.Serialization.Testing;
using Compze.Tests.Infrastructure.Serialization;

namespace Compze.DocumentDb.Testing.Specifications;

public class Given_the_serialization_samples_of_a_document : IDisposable
{
   readonly SampleFiles _files = new();

   ISerializationSamples CreateSamples() =>
      ISerializationSamples.FromFolder(_files.Folder, types => types.MapTypesFromAssemblyContaining<CatPhoto>().MapTypesFromAssemblyContaining<EntityId>(), stores => stores.DocumentDb());

   ///<summary>The consumer's specification: lists a document, and checks the samples.</summary>
   void CheckSamples(Option<string> album) => CreateSamples().Document(new CatPhoto("Tom asleep", album)).AssertEachReadsBack();

   string GetCheckFailureMessage(Option<string> album) => Invoking(() => CheckSamples(album)).Must().Throw<Exception>().Which.Message;

   public void Dispose()
   {
      _files.Dispose();
      GC.SuppressFinalize(this);
   }

   public class after_the_first_check_stored_them : Given_the_serialization_samples_of_a_document
   {
      public after_the_first_check_stored_them() => GetCheckFailureMessage(album: "Cats");

      [XF] public void the_document_has_a_sample_in_the_folder_Documents() => _files.GetSampleNames().Must().SequenceEqual(["Documents/CatPhoto"]);

      [XF] public void the_sample_is_known_by_the_documents_TypeId() =>
         _files.Read("Documents/CatPhoto")["StoredAs"]!.GetValue<string>().Must().Be("d10312c0-2703-4c2e-8421-7ec19868d0db, 0");

      [XF] public void the_sample_holds_the_json_the_document_db_stores() =>
         _files.Read("Documents/CatPhoto")["Stored"]!["Caption"]!.GetValue<string>().Must().Be("Tom asleep");

      [XF] public void it_reads_back_as_the_check_runs_again() => CheckSamples(album: "Cats");

      [XF] public void a_sample_stored_before_a_member_of_the_document_was_removed_reads_back()
      {
         _files.Update("Documents/CatPhoto", sample =>
         {
            sample["SerializedDataVersions"]![typeof(CatPhoto).Assembly.GetName().Name!] = 1;
            sample["Stored"]!["Width"] = 640;
         });

         GetCheckFailureMessage(album: "Cats").Must().Contain("Stored new").NotContain("Don't read back").NotContain("Lost when read back");
      }

      public class and_the_sample_holds_a_member_the_document_no_longer_has : after_the_first_check_stored_them
      {
         readonly string _failure;

         public and_the_sample_holds_a_member_the_document_no_longer_has()
         {
            _files.Update("Documents/CatPhoto", sample => SampleFiles.RenameMember(sample["Stored"]!.AsObject(), "Caption", "Title"));
            _failure = GetCheckFailureMessage(album: "Cats");
         }

         [XF] public void the_check_fails_naming_the_sample_and_the_member() => _failure.Must().Contain("Don't read back").Contain("Documents/CatPhoto.").Contain("Title");

         [XF] public void it_recommends_nothing_for_json_files_which_store_no_document() => _failure.Must().NotContain("JSON files").NotContain("[JsonPropertyName(");
      }
   }

   [XF] public void the_check_fails_naming_a_member_that_holds_None_in_every_document_listed() =>
      GetCheckFailureMessage(album: Option.None).Must().Contain("Members no sample holds a value in").Contain("CatPhoto.Album: at Album");

   [XF] public void the_check_requires_no_document_to_be_listed_since_no_class_says_that_it_is_a_documents() => CreateSamples().AssertEachReadsBack();
}
