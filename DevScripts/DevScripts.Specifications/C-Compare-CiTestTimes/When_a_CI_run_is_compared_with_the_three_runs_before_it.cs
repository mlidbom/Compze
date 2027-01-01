using System.Text.Json;
using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace DevScripts.Specifications.C_Compare_CiTestTimes;

/// <summary>
/// The runs each have one test job. The run took 50 s to build and 90 s to test. The three before it took 40, 50 and 60 s to<br/>
/// build, and 50, 70 and 60 s to test. Their logs have the steps of <c>.github/actions/build-and-test/action.yml</c> as it is now.
/// </summary>
public class When_a_CI_run_is_compared_with_the_three_runs_before_it : ScenarioSpecification<ScenarioRepository, ScriptRun>
{
   protected virtual string StepMissingFromALog => "";
   protected virtual string ConclusionOfTheRunsJob => "success";

   protected override ScriptRun Run(ScenarioRepository repository) =>
      repository.RunDevScriptsCommand($"$env:STEP_MISSING_FROM_A_LOG = '{StepMissingFromALog}'; $env:CONCLUSION_OF_RUN_4 = '{ConclusionOfTheRunsJob}'; "
                                    + "C-Compare-CiTestTimes -RunId 4 | ConvertTo-Json -Compress",
                                      "StandInForCiRuns.ps1");

   /// <summary>What the command returned for the run's one test job.</summary>
   JsonElement Comparison => JsonElement.Parse(Outcome.PrintedLines[^1]);

   double SecondsOrPercent(string property) => Comparison.GetProperty(property).GetDouble();

   [XF] public void it_prints_which_runs_it_compares_with() => Outcome.PrintedText.Must().Contain("Compared with the CI runs 3, 2, 1");

   [XF] public void it_returns_how_long_the_run_s_build_took() => SecondsOrPercent("BuildSeconds").Must().Be(50.0);
   [XF] public void it_returns_how_long_the_run_s_tests_took() => SecondsOrPercent("TestSeconds").Must().Be(90.0);

   [XF] public void it_returns_the_median_of_the_earlier_builds() => SecondsOrPercent("BaselineBuildMedianSeconds").Must().Be(50.0);
   [XF] public void it_returns_the_median_of_the_earlier_tests() => SecondsOrPercent("BaselineTestMedianSeconds").Must().Be(60.0);
   [XF] public void it_returns_the_minimum_of_the_earlier_tests() => SecondsOrPercent("BaselineTestMinimumSeconds").Must().Be(50.0);
   [XF] public void it_returns_the_maximum_of_the_earlier_tests() => SecondsOrPercent("BaselineTestMaximumSeconds").Must().Be(70.0);

   [XF] public void it_returns_that_the_run_s_tests_took_50_percent_longer_than_that_median() => SecondsOrPercent("TestChangePercent").Must().Be(50.0);

   public class and_its_log_has_no_build_although_its_job_succeeded : When_a_CI_run_is_compared_with_the_three_runs_before_it
   {
      protected override string StepMissingFromALog => "Build of run 4";

      [XF] public void it_throws_naming_the_job_the_run_the_build_and_the_action() =>
         Outcome.Must().Satisfy(it => it.ExitCode == 1
                                   && it.PrintedText.Contains("The job 'Test (PgSql:Microsoft:Tcp)' of CI run 4 succeeded", StringComparison.Ordinal)
                                   && it.PrintedText.Contains("doesn't find its build in its log", StringComparison.Ordinal)
                                   && it.PrintedText.Contains(".github/actions/build-and-test", StringComparison.Ordinal));
   }

   public class and_its_log_has_no_tests_although_its_job_succeeded : When_a_CI_run_is_compared_with_the_three_runs_before_it
   {
      protected override string StepMissingFromALog => "Test of run 4";

      [XF] public void it_throws_naming_the_run_and_the_tests() =>
         Outcome.Must().Satisfy(it => it.ExitCode == 1
                                   && it.PrintedText.Contains("of CI run 4 succeeded", StringComparison.Ordinal)
                                   && it.PrintedText.Contains("doesn't find its tests in its log", StringComparison.Ordinal));
   }

   public class and_the_log_of_an_earlier_run_has_no_build : When_a_CI_run_is_compared_with_the_three_runs_before_it
   {
      protected override string StepMissingFromALog => "Build of run 2";

      [XF] public void it_throws_naming_the_earlier_run_and_the_build() =>
         Outcome.Must().Satisfy(it => it.ExitCode == 1
                                   && it.PrintedText.Contains("of CI run 2 succeeded", StringComparison.Ordinal)
                                   && it.PrintedText.Contains("doesn't find its build in its log", StringComparison.Ordinal));
   }

   public class and_its_job_failed_before_its_tests : When_a_CI_run_is_compared_with_the_three_runs_before_it
   {
      protected override string StepMissingFromALog => "Test of run 4";
      protected override string ConclusionOfTheRunsJob => "failure";

      [XF] public void it_still_returns_how_long_the_run_s_build_took() => SecondsOrPercent("BuildSeconds").Must().Be(50.0);
      [XF] public void it_returns_no_time_for_the_run_s_tests() => Comparison.GetProperty("TestSeconds").ValueKind.Must().Be(JsonValueKind.Null);
      [XF] public void it_still_returns_the_median_of_the_earlier_tests() => SecondsOrPercent("BaselineTestMedianSeconds").Must().Be(60.0);
   }
}
