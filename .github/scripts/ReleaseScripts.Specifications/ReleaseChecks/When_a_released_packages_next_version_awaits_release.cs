// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// Compze.Library 1.0.0 is released. Then its code changes and its version becomes 1.1.0, which has no release tag: the release<br/>
/// publishes it.
/// </summary>
public abstract class When_a_released_packages_next_version_awaits_release : ReleaseChecksSpecification
{
   protected ScenarioPackage Library { get; private set; } = null!;

   protected When_a_released_packages_next_version_awaits_release() => Given(repository =>
   {
      Library = repository.AddPackage(LibraryId);
      repository.Commit("Add the library");
      repository.Release(Library);
   });

   void ChangeTheLibraryForVersion1_1_0()
   {
      Library.ChangeCode();
      Library.SetVersion("1.1.0");
   }

   public class and_its_changelog_has_a_section_for_it : When_a_released_packages_next_version_awaits_release
   {
      public and_its_changelog_has_a_section_for_it() => Given(repository =>
      {
         ChangeTheLibraryForVersion1_1_0();
         Library.AddChangelogSection("1.1.0", "- Changes the library.");
         repository.Commit("Prepare the library's release");
      });

      [XF] public void the_checks_exit_with_0_passing_the_release() => Outcome.Run.ExitCode.Must().Be(0);

      [XF] public void the_version_is_staged_for_publishing() => Outcome.StagedPackages.Must().SequenceEqual(["Compze.Library 1.1.0"]);

      [XF] public void the_checks_show_the_release_its_tag_at_the_commit_checked_out_its_files_and_the_versions_changelog_section_as_its_release_notes() =>
         Printed.Must().Contain(Lines("── Compze.Library v1.1.0 ──",
                                      $"  Release Compze.Library/v1.1.0 at {Outcome.CommitCheckedOut}",
                                      "    Files: Compze.Library.1.1.0.nupkg",
                                      "    ┌──────────────────────────────────",
                                      "    │ - Changes the library.",
                                      "    └──────────────────────────────────"));
   }

   public class and_its_changelog_has_no_section_for_it : When_a_released_packages_next_version_awaits_release
   {
      public and_its_changelog_has_no_section_for_it() => Given(repository =>
      {
         ChangeTheLibraryForVersion1_1_0();
         repository.Commit("Change the library");
      });

      [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_refusal_names_the_version_and_the_changelog_that_lacks_its_section() =>
         Outcome.Run.PrintedLines.Must().Satisfy(lines => lines.Any(line => line.StartsWith("  - No changelog entry for version 1.1.0 in ", StringComparison.Ordinal)
                                                                         && line.Replace('\\', '/').EndsWith("/src/Compze.Library/CHANGELOG.md", StringComparison.Ordinal)));

      [XF] public void nothing_is_staged_for_publishing() => Outcome.StagedPackages.Must().BeEmpty();
   }

   /// <summary>
   /// Compze.Application 1.0.0, released after Compze.Library 1.0.0, references Compze.Library's project, which grants it<br/>
   /// InternalsVisibleTo: Compze.Application's package requires exactly Compze.Library 1.0.0.
   /// </summary>
   public class and_a_released_package_that_uses_its_internals_is_left_at_its_released_version : When_a_released_packages_next_version_awaits_release
   {
      public and_a_released_package_that_uses_its_internals_is_left_at_its_released_version() => Given(repository =>
      {
         var application = repository.AddPackage(ApplicationId);
         application.ReferenceProjectOf(Library);
         Library.GrantInternalsVisibleTo(application);
         repository.Commit("Add the application, which uses the library's internals");
         repository.Release(application);
         ChangeTheLibraryForVersion1_1_0();
         Library.AddChangelogSection("1.1.0", "- Changes the library.");
         repository.Commit("Prepare the library's release");
      });

      [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_refusal_names_the_package_left_behind_and_how_to_release_it_too() =>
         Printed.Must().Contain("  - Compze.Application uses the internals of Compze.Library, which the release publishes, but the release leaves Compze.Application at 1.0.0, built against their released versions. Release it too: C-Prepare-Release prepares it.");
   }
}
