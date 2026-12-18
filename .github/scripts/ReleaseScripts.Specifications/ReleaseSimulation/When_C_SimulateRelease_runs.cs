using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ReleaseSimulation;

/// <summary>
/// <c>C-SimulateRelease</c> runs, as a person runs it before merging a release, on a repository where Compze.Library is released at<br/>
/// Compze's one version, 1.0.0: it refuses what the release would refuse, packs, and runs the release checks.
/// </summary>
public abstract class When_C_SimulateRelease_runs : ScenarioSpecification<ScenarioRepository, ScriptRun>
{
   protected ScenarioPackage Library { get; private set; } = null!;

   protected When_C_SimulateRelease_runs() => Given(repository =>
   {
      Library = repository.AddPackage("Compze.Library");
      repository.Commit("Add the library");
      repository.ReleaseTheVersion();
   });

   protected override ScriptRun Run(ScenarioRepository repository) => repository.RunDevScriptsCommand("C-SimulateRelease");

   public class and_the_release_is_the_one_C_Prepare_Release_prepared : When_C_SimulateRelease_runs
   {
      public and_the_release_is_the_one_C_Prepare_Release_prepared() => Given(repository =>
      {
         Library.ChangeCode();
         Library.AddChangelogEntry("- Adds a greeting.");
         repository.Commit("Add a greeting to the library");
         repository.PrepareTheRelease();
         repository.Commit("Prepare the release");
      });

      [XF] public void it_succeeds() => Outcome.ExitCode.Must().Be(0);

      [XF] public void it_shows_the_version_the_release_publishes() => Outcome.PrintedText.Must().Contain(ScriptRun.Lines("New packages to release:", "  Compze.Library v1.1.0"));

      /// <summary>After the preparation, the changelog's <c>## Unreleased</c> section gains an entry, as when a merge of main brings one.</summary>
      public class and_an_entry_is_added_after_the_preparation : and_the_release_is_the_one_C_Prepare_Release_prepared
      {
         public and_an_entry_is_added_after_the_preparation() => Given(repository =>
         {
            Library.AddChangelogEntry("- Adds a farewell.");
            repository.Commit("Add a farewell to the library");
         });

         [XF] public void it_fails() => Outcome.ExitCode.Must().Be(1);

         [XF] public void it_refuses_naming_the_entry_and_saying_to_prepare_again() =>
            Outcome.PrintedText.Must().Contain(ScriptRun.Lines("C-SimulateRelease refuses: these changelogs have entries in their ## Unreleased sections, which would be in no release's notes. Run C-Prepare-Release, which moves them into the section of the version being released.",
                                                               "  src/Compze.Library/CHANGELOG.md:",
                                                               "    - Adds a farewell."));
      }
   }

   /// <summary>The released 1.0.0 section of Compze.Library's changelog gains an entry.</summary>
   public class and_a_released_section_gained_an_entry : When_C_SimulateRelease_runs
   {
      public and_a_released_section_gained_an_entry() => Given(repository =>
      {
         Library.AddChangelogEntryUnder("1.0.0", "- Adds a wave.");
         repository.Commit("Add a wave to the library");
      });

      [XF] public void it_fails() => Outcome.ExitCode.Must().Be(1);

      [XF] public void it_refuses_naming_the_section_and_the_entry_its_release_did_not_publish() =>
         Outcome.PrintedText.Must().Contain(ScriptRun.Lines("  src/Compze.Library/CHANGELOG.md, its 1.0.0 section, released as Compze.Library/v1.0.0:",
                                                            "    not released: - Adds a wave."));
   }
}
