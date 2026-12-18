using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

namespace ReleaseScripts.Specifications.ReleasePreparation;

/// <summary>
/// Compze.Library and Compze.Application are released at Compze's one version, 1.0.0. Then Compze.Library's code changes, and its<br/>
/// changelog's <c>## Unreleased</c> section gains the entry that describes the change, as entries are added during development.<br/>
/// C-Prepare-Release prepares the release.
/// </summary>
public class When_a_changelog_gained_an_entry_since_the_release : ReleasePreparationSpecification
{
   protected ScenarioPackage Library { get; private set; } = null!;

   public When_a_changelog_gained_an_entry_since_the_release() => Given(repository =>
   {
      Library = repository.AddPackage(LibraryId);
      repository.AddPackage(ApplicationId);
      repository.Commit("Add the library and the application");
      repository.ReleaseTheVersion();
      Library.ChangeCode();
      Library.AddChangelogEntry("- Adds a greeting.");
      repository.Commit("Add a greeting to the library");
   });

   [XF] public void the_preparation_succeeds() => Outcome.Run.ExitCode.Must().Be(0);

   [XF] public void Compzes_version_is_raised_to_the_next_minor_version() => Outcome.Version.Must().Be("1.1.0");

   [XF] public void the_entry_moves_into_a_section_for_the_new_version_below_an_empty_Unreleased_section() =>
      Outcome.ChangelogOf(LibraryId).Must().Be(Lines("# Compze.Library",
                                                     "",
                                                     "## Unreleased",
                                                     "",
                                                     "## 1.1.0",
                                                     "",
                                                     "- Adds a greeting.",
                                                     "",
                                                     "## 1.0.0",
                                                     "",
                                                     "- The first release.",
                                                     ""));

   [XF] public void the_package_with_no_entry_gets_a_section_that_says_it_has_no_changes_of_its_own() =>
      Outcome.ChangelogOf(ApplicationId).Must().Be(Lines("# Compze.Application",
                                                         "",
                                                         "## Unreleased",
                                                         "",
                                                         "## 1.1.0",
                                                         "",
                                                         "- No changes of its own: every release publishes all of Compze's packages.",
                                                         "",
                                                         "## 1.0.0",
                                                         "",
                                                         "- The first release.",
                                                         ""));

   public class and_a_patch_is_asked_for : When_a_changelog_gained_an_entry_since_the_release
   {
      protected override string CommandLine => "C-Prepare-Release -Patch";

      [XF] public void the_patch_version_is_raised() => Outcome.Version.Must().Be("1.0.1");
   }

   public class and_a_version_is_given : When_a_changelog_gained_an_entry_since_the_release
   {
      protected override string CommandLine => "C-Prepare-Release -Version 2.0.0";

      [XF] public void the_version_is_raised_to_it() => Outcome.Version.Must().Be("2.0.0");
   }

   public class and_the_version_given_is_one_a_release_published : When_a_changelog_gained_an_entry_since_the_release
   {
      protected override string CommandLine => "C-Prepare-Release -Version 1.0.0";

      [XF] public void the_preparation_fails() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void it_refuses_naming_the_release_it_must_be_higher_than() =>
         Printed.Must().Contain("C-Prepare-Release refuses, and changed nothing: 1.0.0 isn't higher than 1.0.0, which a release published of Compze.Library.");

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }

   /// <summary>The preparation's changes are committed, and C-Prepare-Release runs again.</summary>
   public class and_it_runs_again_once_the_preparation_is_committed : When_a_changelog_gained_an_entry_since_the_release
   {
      public and_it_runs_again_once_the_preparation_is_committed() => Given(repository =>
      {
         repository.PrepareTheRelease();
         repository.Commit("Prepare the release");
      });

      [XF] public void it_succeeds_changing_no_file() => new { Outcome.Run.ExitCode, Outcome.ChangedFiles }.Must().Satisfy(it => it.ExitCode == 0 && it.ChangedFiles.Count == 0);
   }

   /// <summary>The preparation's changes are committed, then the <c>## Unreleased</c> section gains another entry, and C-Prepare-Release runs again.</summary>
   public class and_the_Unreleased_section_gains_an_entry_after_the_preparation : When_a_changelog_gained_an_entry_since_the_release
   {
      public and_the_Unreleased_section_gains_an_entry_after_the_preparation() => Given(repository =>
      {
         repository.PrepareTheRelease();
         repository.Commit("Prepare the release");
         Library.AddChangelogEntry("- Adds a farewell.");
         repository.Commit("Add a farewell to the library");
      });

      [XF] public void the_version_stays_the_one_prepared() => Outcome.Version.Must().Be("1.1.0");

      [XF] public void the_new_entry_joins_the_section_for_the_new_version() =>
         Outcome.ChangelogOf(LibraryId).Must().Contain(Lines("## Unreleased", "", "## 1.1.0", "", "- Adds a greeting.", "- Adds a farewell.", "", "## 1.0.0"));
   }

   /// <summary>Main has a commit that this checkout hasn't merged, as when another branch merges meanwhile.</summary>
   public class and_main_has_a_commit_this_checkout_lacks : When_a_changelog_gained_an_entry_since_the_release
   {
      public and_main_has_a_commit_this_checkout_lacks() => Given(repository => repository.MainGainsACommitThisCheckoutLacks());

      [XF] public void the_preparation_fails() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void it_refuses_saying_to_merge_main() =>
         Printed.Must().Contain("C-Prepare-Release refuses, and changed nothing: main has commits this checkout hasn't merged, and the release must come after main's. Merge origin/main, then prepare.");

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }

   /// <summary>
   /// The released 1.0.0 section of Compze.Library's changelog gains an entry, as a merge of main can leave the entry a branch added to<br/>
   /// <c>## Unreleased</c> once main has released.
   /// </summary>
   public class and_a_released_section_gained_an_entry : When_a_changelog_gained_an_entry_since_the_release
   {
      public and_a_released_section_gained_an_entry() => Given(repository =>
      {
         Library.AddChangelogEntryUnder("1.0.0", "- Adds a wave.");
         repository.Commit("Add a wave to the library");
      });

      [XF] public void the_preparation_fails() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void it_refuses_naming_the_section_and_the_entry_its_release_did_not_publish() =>
         Printed.Must().Contain(Lines("  src/Compze.Library/CHANGELOG.md, its 1.0.0 section, released as Compze.Library/v1.0.0:",
                                      "    not released: - Adds a wave."));

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }
}
