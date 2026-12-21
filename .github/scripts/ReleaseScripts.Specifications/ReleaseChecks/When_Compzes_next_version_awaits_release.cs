using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// Compze.Library and Compze.Application are released at Compze's one version, 1.0.0. Then Compze.Library's code changes and Compze's<br/>
/// version becomes 1.1.0, which has no release tag: the release publishes every package at it.
/// </summary>
public abstract class When_Compzes_next_version_awaits_release : ReleaseChecksSpecification
{
   protected ScenarioPackage Library { get; private set; } = null!;
   protected ScenarioPackage Application { get; private set; } = null!;

   protected When_Compzes_next_version_awaits_release() => Given(repository =>
   {
      Library = repository.AddPackage(LibraryId);
      Application = repository.AddPackage(ApplicationId);
      repository.Commit("Add the library and the application");
      repository.ReleaseCurrentVersion();
      Library.ChangeCode();
      repository.SetVersion("1.1.0");
   });

   public class and_every_changelog_has_a_section_for_it : When_Compzes_next_version_awaits_release
   {
      public and_every_changelog_has_a_section_for_it() => Given(repository =>
      {
         Library.AddChangelogSection("1.1.0", "- Changes the library.");
         Application.AddChangelogSection("1.1.0", "- No changes of its own: every release publishes all of Compze's packages.");
         repository.Commit("Prepare the release");
      });

      [XF] public void the_checks_exit_with_0_passing_the_release() => Outcome.Run.ExitCode.Must().Be(0);

      [XF] public void every_package_is_staged_for_publishing_at_the_version() => Outcome.StagedPackages.Must().SequenceEqual(["Compze.Application 1.1.0", "Compze.Library 1.1.0"]);

      [XF] public void the_checks_show_the_release_its_one_tag_at_the_commit_checked_out_and_every_packages_files() =>
         Printed.Must().Contain(Lines("── Compze v1.1.0 ──",
                                      $"  Release v1.1.0 at {Outcome.CommitCheckedOut}",
                                      "    Files: Compze.Application.1.1.0.nupkg, Compze.Library.1.1.0.nupkg"));

      [XF] public void the_release_notes_are_the_changelog_sections_of_the_packages_with_changes_of_their_own() =>
         Printed.Must().Contain(Lines("    ┌──────────────────────────────────",
                                      "    │ ## Compze.Library",
                                      "    │ ",
                                      "    │ - Changes the library.",
                                      "    │ ",
                                      "    │ ---",
                                      "    │ ",
                                      "    │ Every Compze package is released at this version. Those not named above have no changes of their own.",
                                      "    └──────────────────────────────────"));
   }

   public class and_a_changelog_has_no_section_for_it : When_Compzes_next_version_awaits_release
   {
      public and_a_changelog_has_no_section_for_it() => Given(repository =>
      {
         Library.AddChangelogSection("1.1.0", "- Changes the library.");
         repository.Commit("Prepare the library's release");
      });

      [XF] public void the_checks_exit_with_1_rejecting_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_rejection_names_the_version_and_the_changelog_that_lacks_its_section() =>
         Outcome.Run.PrintedLines.Must().Satisfy(lines => lines.Any(line => line.StartsWith("  - No changelog entry for version 1.1.0 in ", StringComparison.Ordinal)
                                                                         && line.Replace('\\', '/').EndsWith("/src/Compze.Application/CHANGELOG.md", StringComparison.Ordinal)));

      [XF] public void nothing_is_staged_for_publishing() => Outcome.StagedPackages.Must().BeEmpty();
   }

   /// <summary>Compze.Stray's project file states a version of its own, 3.0.0, as every package's did before Compze's one version.</summary>
   public class and_a_package_is_at_a_version_of_its_own : When_Compzes_next_version_awaits_release
   {
      public and_a_package_is_at_a_version_of_its_own() => Given(repository =>
      {
         Library.AddChangelogSection("1.1.0", "- Changes the library.");
         Application.AddChangelogSection("1.1.0", "- No changes of its own.");
         repository.AddIndependentlyVersionedPackage("Compze.Stray", "3.0.0");
         repository.Commit("Prepare the release, and add a package at a version of its own");
      });

      [XF] public void the_checks_exit_with_1_rejecting_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_rejection_names_the_package_its_version_and_Compzes() =>
         Printed.Must().Contain("  - Compze.Stray is packed at 3.0.0: every Compze package is released at Compze's one version, 1.1.0, which CompzeVersion.props sets. Does its project file state a <Version> of its own?");

      [XF] public void nothing_is_staged_for_publishing() => Outcome.StagedPackages.Must().BeEmpty();
   }
}
