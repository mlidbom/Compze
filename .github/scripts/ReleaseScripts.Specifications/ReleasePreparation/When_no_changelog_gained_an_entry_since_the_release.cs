using Compze.Must;
using Compze.xUnitBDD;

namespace ReleaseScripts.Specifications.ReleasePreparation;

/// <summary>Compze.Library is released at Compze's one version, 1.0.0, and no changelog entry has been added since. C-Prepare-Release runs.</summary>
public class When_no_changelog_gained_an_entry_since_the_release : ReleasePreparationSpecification
{
   public When_no_changelog_gained_an_entry_since_the_release() => Given(repository =>
   {
      repository.AddPackage(LibraryId);
      repository.Commit("Add the library");
      repository.ReleaseCurrentVersion();
   });

   [XF] public void the_preparation_fails() => Outcome.Run.ExitCode.Must().Be(1);

   [XF] public void it_rejects_the_release_and_explains_why_changelog_entries_are_required() =>
      Printed.Must().Contain("C-Prepare-Release rejected the release and changed no files. No package has changelog entries, files under src/<PackageId>/changelog-entries, and a release's notes say what it changes.");

   [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
}
