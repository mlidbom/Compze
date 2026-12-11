// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleaseSimulation;

/// <summary>
/// <c>C-SimulateRelease -NoSummary</c> runs, as a person runs it before merging a release, on a repository where Compze.Library 1.0.0<br/>
/// is released: it refuses what the release would refuse, packs, and runs the release checks.
/// </summary>
public abstract class When_C_SimulateRelease_runs : ScenarioSpecification<ScriptRun>
{
   protected ScenarioPackage Library { get; private set; } = null!;

   protected When_C_SimulateRelease_runs() => Given(repository =>
   {
      Library = repository.AddPackage("Compze.Library");
      repository.Commit("Add the library");
      repository.Release(Library);
   });

   protected override ScriptRun Run(ScenarioRepository repository) => repository.RunDevScriptsCommand("C-SimulateRelease -NoSummary");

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

      /// <summary>As the shared feed answered a read of C-SimulateRelease's on 2026-12-11, which then stopped: the scripts read each feed again.</summary>
      public class and_each_public_feed_answers_its_next_read_with_a_server_error : and_the_release_is_the_one_C_Prepare_Release_prepared
      {
         public and_each_public_feed_answers_its_next_read_with_a_server_error() => Given(repository => repository.AnswerTheNextReadOfEachPublicFeedWithAServerError());

         [XF] public void it_succeeds_all_the_same() => Outcome.ExitCode.Must().Be(0);

         [XF] public void it_warns_that_it_reads_the_shared_feed_again() =>
            Outcome.PrintedLines.Must().Satisfy(lines => lines.Any(line => line.Contains("/shared-feed/", StringComparison.Ordinal) && line.EndsWith(" answered 503: trying again in 5 s.", StringComparison.Ordinal)));

         [XF] public void it_warns_that_it_reads_nuget_org_again() =>
            Outcome.PrintedLines.Must().Satisfy(lines => lines.Any(line => line.Contains("/nuget.org/", StringComparison.Ordinal) && line.EndsWith(" answered 503: trying again in 5 s.", StringComparison.Ordinal)));
      }
   }

   public class and_the_released_package_changed_without_a_changelog_entry : When_C_SimulateRelease_runs
   {
      public and_the_released_package_changed_without_a_changelog_entry() => Given(repository =>
      {
         Library.ChangeCode();
         repository.Commit("Change the library");
      });

      [XF] public void it_fails() => Outcome.ExitCode.Must().Be(1);

      [XF] public void it_refuses_naming_the_package_and_its_changed_file() =>
         Outcome.PrintedText.Must().Contain(ScriptRun.Lines("C-SimulateRelease refuses: What these packages ship changed since their release, and the release would leave them at their released version:",
                                                            "  Compze.Library 1.0.0, released as Compze.Library/v1.0.0:",
                                                            "    files changed since the release:",
                                                            "      src/Compze.Library/Code.cs"));
   }
}
