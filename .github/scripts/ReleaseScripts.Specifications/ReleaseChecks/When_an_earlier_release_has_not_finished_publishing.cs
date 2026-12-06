// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// Create Releases publishes a release to the shared feed, then tags each version. Until it has done both, the next release would<br/>
/// take the earlier release's versions for its own, so the checks refuse while a version is one and not the other.
/// </summary>
public abstract class When_an_earlier_release_has_not_finished_publishing : ReleaseChecksSpecification
{
   public class and_a_version_with_its_release_tag_is_on_no_public_feed : When_an_earlier_release_has_not_finished_publishing
   {
      public and_a_version_with_its_release_tag_is_on_no_public_feed() => Given(repository =>
      {
         var library = repository.AddPackage(LibraryId);
         repository.Commit("Add the library");
         repository.TagTheRelease(library);
      });

      [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_refusal_names_the_version_and_what_to_find_out() =>
         Printed.Must().Contain(Lines("::error::An earlier release hasn't finished publishing:",
                                      "  - Compze.Library 1.0.0 has its release tag, but neither public feed has it. Create Releases tags a version only once the shared feed serves it, and removes it from the shared feed only once nuget.org serves it: find out what made the tag, or removed the version, before releasing."));
   }

   public class and_a_published_version_has_no_release_tag : When_an_earlier_release_has_not_finished_publishing
   {
      public and_a_published_version_has_no_release_tag() => Given(repository =>
      {
         var library = repository.AddPackage(LibraryId);
         repository.Commit("Add the library");
         repository.Publish(library);
      });

      [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_refusal_names_the_version_and_the_job_that_tags_it() =>
         Printed.Must().Contain(Lines("::error::An earlier release hasn't finished publishing:",
                                      "  - Compze.Library 1.0.0 is published, but has no release tag Compze.Library/v1.0.0: wait for the github-releases job of the release that published it, which tags it, or rerun the job if it failed. If that release is done, fetch its tags: git fetch --tags."));
   }
}
