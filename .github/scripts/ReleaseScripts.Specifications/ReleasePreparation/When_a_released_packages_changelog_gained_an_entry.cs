// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleasePreparation;

/// <summary>
/// Compze.Library 1.0.0 is released. Then its code changes, and the top section of its changelog, the released version's, gains the<br/>
/// entry that describes the change, as entries are added during development. C-Prepare-Release prepares its release.
/// </summary>
public class When_a_released_packages_changelog_gained_an_entry : ReleasePreparationSpecification
{
   protected ScenarioPackage Library { get; private set; } = null!;

   public When_a_released_packages_changelog_gained_an_entry() => Given(repository =>
   {
      Library = repository.AddPackage(LibraryId);
      repository.Commit("Add the library");
      repository.Release(Library);
      Library.ChangeCode();
      Library.AddChangelogEntry("- Adds a greeting.");
      repository.Commit("Add a greeting to the library");
   });

   [XF] public void the_preparation_succeeds() => Outcome.Run.ExitCode.Must().Be(0);

   [XF] public void the_minor_version_is_bumped() => Outcome.VersionOf(LibraryId).Must().Be("1.1.0");

   [XF] public void the_gained_entry_moves_into_a_section_for_the_new_version_above_the_released_section_which_is_as_it_was_released() =>
      Outcome.ChangelogOf(LibraryId).Must().Be(Lines("# Compze.Library",
                                                     "",
                                                     "## 1.1.0",
                                                     "",
                                                     "- Adds a greeting.",
                                                     "",
                                                     "## 1.0.0",
                                                     "",
                                                     "- The first release.",
                                                     ""));

   [XF] public void the_preparation_reports_the_package_its_versions_and_why_it_was_prepared() =>
      Printed.Must().Contain("PackageId=Compze.Library; From=1.0.0; To=1.1.0; Reason=its changelog");

   public class and_patch_bumps_are_asked_for : When_a_released_packages_changelog_gained_an_entry
   {
      protected override string CommandLine => "C-Prepare-Release -Patch";

      [XF] public void the_patch_version_is_bumped() => Outcome.VersionOf(LibraryId).Must().Be("1.0.1");
   }

   /// <summary>The preparation's changes are committed, and C-Prepare-Release runs again.</summary>
   public class and_it_runs_again_once_the_preparation_is_committed : When_a_released_packages_changelog_gained_an_entry
   {
      public and_it_runs_again_once_the_preparation_is_committed() => Given(repository =>
      {
         repository.PrepareTheRelease();
         repository.Commit("Prepare the release");
      });

      [XF] public void it_succeeds_changing_no_file() => new { Outcome.Run.ExitCode, Outcome.ChangedFiles }.Must().Satisfy(it => it.ExitCode == 0 && it.ChangedFiles.Count == 0);
   }

   /// <summary>Before the entry was added, the package's code changed, and the changes were acknowledged as shipping nothing a consumer sees.</summary>
   public class and_earlier_changes_to_it_were_acknowledged : When_a_released_packages_changelog_gained_an_entry
   {
      public and_earlier_changes_to_it_were_acknowledged() => Given(repository =>
      {
         Library.ChangeCode();
         repository.Commit("Change a comment in the library");
         repository.AcknowledgeUnreleasedChanges(Library, "A comment only.");
         repository.Commit("Acknowledge the library's changes");
      });

      [XF] public void its_acknowledgement_is_removed_since_the_release_ships_its_changes() =>
         Outcome.AcknowledgedUnreleasedChanges.Must().Satisfy(it => !it.Contains(LibraryId, StringComparison.Ordinal));
   }

   /// <summary><c>-PatchPackageId Compze.Application</c> names a released package that hasn't changed, and so isn't prepared.</summary>
   public class and_PatchPackageId_names_a_package_it_does_not_prepare : When_a_released_packages_changelog_gained_an_entry
   {
      public and_PatchPackageId_names_a_package_it_does_not_prepare() => Given(repository =>
      {
         var application = repository.AddPackage(ApplicationId);
         repository.Commit("Add the application");
         repository.Release(application);
      });

      protected override string CommandLine => "C-Prepare-Release -PatchPackageId Compze.Application";

      [XF] public void the_preparation_fails() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void it_refuses_naming_the_package() =>
         Printed.Must().Contain("C-Prepare-Release refuses, and prepared nothing: -PatchPackageId names packages it doesn't prepare in this run: Compze.Application.");

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }

   /// <summary>Compze.Application 1.0.0 is released, and then its code changes, but its changelog gains no entry.</summary>
   public class and_another_released_packages_code_changed_without_an_entry : When_a_released_packages_changelog_gained_an_entry
   {
      public and_another_released_packages_code_changed_without_an_entry() => Given(repository =>
      {
         var application = repository.AddPackage(ApplicationId);
         repository.Commit("Add the application");
         repository.Release(application);
         application.ChangeCode();
         repository.Commit("Change the application");
      });

      [XF] public void the_preparation_fails() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void it_refuses_naming_the_other_package_and_its_changed_file() =>
         Printed.Must().Contain(Lines("C-Prepare-Release refuses, and prepared nothing: What these packages ship changed since their release, and the release would leave them at their released version:",
                                      "  Compze.Application 1.0.0, released as Compze.Application/v1.0.0:",
                                      "    files changed since the release:",
                                      "      src/Compze.Application/Code.cs"));

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }

   /// <summary>
   /// Compze.Application 1.0.0 is released referencing Compze.Library's project, which grants it InternalsVisibleTo: its package<br/>
   /// requires exactly Compze.Library 1.0.0, and its changelog gains no entry.
   /// </summary>
   public class and_a_released_package_uses_its_internals : When_a_released_packages_changelog_gained_an_entry
   {
      public and_a_released_package_uses_its_internals() => Given(repository =>
      {
         var application = repository.AddPackage(ApplicationId);
         application.ReferenceProjectOf(Library);
         Library.GrantInternalsVisibleTo(application);
         repository.Commit("Add the application, which uses the library's internals");
         repository.Release(application);
      });

      [XF] public void that_packages_patch_version_is_bumped_too() => Outcome.VersionOf(ApplicationId).Must().Be("1.0.1");

      [XF] public void that_packages_new_section_names_the_exact_version_it_requires_now() =>
         Outcome.ChangelogOf(ApplicationId).Must().Be(Lines("# Compze.Application",
                                                            "",
                                                            "## 1.0.1",
                                                            "",
                                                            "- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Library 1.1.0 (was 1.0.0). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.",
                                                            "",
                                                            "## 1.0.0",
                                                            "",
                                                            "- The first release.",
                                                            ""));

      [XF] public void the_preparation_reports_why_that_package_was_prepared() =>
         Printed.Must().Contain("PackageId=Compze.Application; From=1.0.0; To=1.0.1; Reason=uses the internals of Compze.Library");
   }
}
