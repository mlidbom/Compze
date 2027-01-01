using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace DevScripts.Specifications.C_Verify_ReleaseCommit;

/// <summary>CI skipped the test jobs on the pushed commit. Its parent has a CI run of its own.</summary>
public abstract class When_the_pushed_commit_has_skipped_its_tests : ScenarioSpecification<ScenarioRepository, ScriptRun>
{
   protected virtual string EarlierRun => "passed";
   protected virtual string NewRunInGitHubsList => "completed";
   protected virtual string Verify => "C-Verify-ReleaseCommit -Branch main";

   protected override ScriptRun Run(ScenarioRepository repository) =>
      repository.RunDevScriptsCommand($"$env:EARLIER_RUN = '{EarlierRun}'; $env:NEW_RUN_IN_THE_LIST = '{NewRunInGitHubsList}'; {Verify}", "StandInForGitHub.ps1");

   /// <summary>A memory commit leaves everything CI tests unchanged.</summary>
   public class and_only_a_memory_changed : When_the_pushed_commit_has_skipped_its_tests
   {
      public and_only_a_memory_changed() => Given(it =>
      {
         it.WriteFile(".aigents/memory/note.md", "A note");
         it.Commit("Add a memory");
      });

      [XF] public void it_reports_the_parent_as_covering_the_pushed_commit() =>
         Outcome.PrintedText.Must().Contain("which is the same to CI as commit");

      [XF] public void it_checks_the_earlier_builds_and_verifies_without_starting_or_waiting_for_a_run() =>
         Outcome.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("actions/runs/1 ran succeeded", StringComparison.Ordinal)
                                                       && it.PrintedText.Contains("builds of CI reported no warnings", StringComparison.Ordinal)
                                                       && !it.PrintedText.Contains("waiting for", StringComparison.Ordinal));

      /// <summary>A resumed wait for the skipped run still needs the build logs of the run that tested the code.</summary>
      public class and_the_wait_for_the_skipped_run_is_resumed : and_only_a_memory_changed
      {
         protected override string Verify => "C-Verify-ReleaseCommit -RunId 2";

         [XF] public void it_waits_for_the_requested_run_and_reads_the_covering_runs_build_logs() =>
            Outcome.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("waiting for https://github.com/mlidbom/Compze/actions/runs/2", StringComparison.Ordinal)
                                                          && it.PrintedText.Contains("actions/runs/1 ran succeeded", StringComparison.Ordinal)
                                                          && it.PrintedText.Contains("builds of CI reported no warnings", StringComparison.Ordinal));
      }

      /// <summary>The parent passed with a build warning.</summary>
      public class but_the_earlier_build_warned : and_only_a_memory_changed
      {
         protected override string EarlierRun => "warning";

         [XF] public void it_rejects_verification_because_of_the_warning() =>
            Outcome.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("builds of CI reported 1 warning", StringComparison.Ordinal));
      }

      /// <summary>The parent's test jobs still run.</summary>
      public class and_the_earlier_run_is_still_running : and_only_a_memory_changed
      {
         protected override string EarlierRun => "running";

         [XF] public void it_waits_for_the_earlier_run_then_verifies() =>
            Outcome.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("waiting for https://github.com/mlidbom/Compze/actions/runs/1", StringComparison.Ordinal));
      }

      /// <summary>The earlier run succeeded with just one test job.</summary>
      public class but_the_earlier_run_lacked_part_of_the_matrix : and_only_a_memory_changed
      {
         protected override string EarlierRun => "partial";

         [XF] public void it_starts_full_CI_and_verifies_the_new_run() =>
            Outcome.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("actions/runs/3 ran succeeded", StringComparison.Ordinal));
      }
   }

   /// <summary>The parent's tests say nothing about a new script.</summary>
   public class and_a_script_changed : When_the_pushed_commit_has_skipped_its_tests
   {
      public and_a_script_changed() => Given(it =>
      {
         it.WriteFile("build.ps1", "Write-Host 'Build'");
         it.Commit("Add a build script");
      });

      [XF] public void it_starts_full_CI_and_verifies_the_new_run() =>
         Outcome.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("actions/runs/3 ran succeeded", StringComparison.Ordinal));

      /// <summary>As on 2027-01-01, GitHub's list of the commit's runs lacks the new run for a while after that run has completed.</summary>
      public class and_GitHubs_list_lacks_the_completed_run_at_first : and_a_script_changed
      {
         protected override string NewRunInGitHubsList => "missing at first";

         [XF] public void it_waits_for_the_list_then_verifies_the_new_run() =>
            Outcome.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("actions/runs/3 ran succeeded", StringComparison.Ordinal));
      }

      public class and_GitHubs_list_has_the_completed_run_in_progress_at_first : and_a_script_changed
      {
         protected override string NewRunInGitHubsList => "in progress at first";

         [XF] public void it_waits_for_the_list_then_verifies_the_new_run() =>
            Outcome.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("actions/runs/3 ran succeeded", StringComparison.Ordinal));
      }

      public class but_GitHubs_list_never_contains_the_completed_run : and_a_script_changed
      {
         protected override string NewRunInGitHubsList => "missing";

         [XF] public void it_rejects_verification_naming_the_run_its_conclusion_and_the_list() =>
            Outcome.Must().Satisfy(it => it.ExitCode == 1
                                      && it.PrintedText.Contains("https://github.com/mlidbom/Compze/actions/runs/3 completed with the conclusion success, but GitHub's list", StringComparison.Ordinal)
                                      && !it.PrintedText.Contains("No CI run covers", StringComparison.Ordinal));
      }
   }
}
