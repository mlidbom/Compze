using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

namespace ReleaseScripts.Specifications.CiCoverage;

/// <summary>
/// A CI run relies on an earlier CI run of its commit that is still running: it skips its test jobs, waits for that run, and takes its<br/>
/// conclusion, so that it shows green only when that run passed. Here run 1 never ends, unless a nested scenario ends it while the<br/>
/// wait reads it.
/// </summary>
public class When_an_earlier_CI_run_of_the_commit_is_still_running : CiCoverageSpecification
{
   /// <summary>
   /// The longest wait of a scenario whose run ends after the wait's first read: long, as it ends at the second read. The 3 s of a run<br/>
   /// that never ends counts from before the first read, which took that long on a busy Windows runner, so that the wait failed before<br/>
   /// it read the run again (CI run 48800469110, 2026-12-11).
   /// </summary>
   static readonly TimeSpan TheLongestWaitOfARunThatEnds = TimeSpan.FromMinutes(1);

   ScenarioCiRun _earlierRun = null!;

   public When_an_earlier_CI_run_of_the_commit_is_still_running() => Given(repository => _earlierRun = repository.AddCiRun());

   [XF] public void the_run_skips_its_test_jobs() => Outcome.SkipsItsTestJobs.Must().BeTrue();

   [XF] public void the_run_waits_for_it() => Outcome.RunItWaitsFor.Must().Be(1L);

   [XF] public void the_look_says_that_the_run_waits_for_it() =>
      LookPrinted.Must().Contain($"An earlier CI run of commit {Outcome.Commit} is still running: {UrlOfRun(1)}. The commit is not tested again: this run waits for that run, and takes its conclusion.");

   [XF] public void the_wait_says_how_often_it_reads_the_run_and_how_long_it_waits_at_most() =>
      WaitPrinted.Must().Contain($"CI run {UrlOfRun(1)}, of commit {Outcome.Commit} on main, which this run relies on, is still running: this run waits for it, reading it every 0.1 s, for at most 3 s.");

   [XF] public void the_wait_fails_once_it_has_waited_the_longest_it_waits() => Outcome.Wait!.ExitCode.Must().Be(1);

   [XF] public void the_failure_names_the_run_and_the_longest_wait() =>
      WaitPrinted.Must().Contain($"::error::CI run {UrlOfRun(1)}, of commit {Outcome.Commit} on main, which this run relies on, is still running after 3 s, the longest this run waits for it: this run fails.");

   public class and_then_passes : When_an_earlier_CI_run_of_the_commit_is_still_running
   {
      protected override TimeSpan LongestWait => TheLongestWaitOfARunThatEnds;

      public and_then_passes() => Given(_ => _earlierRun.CompleteAfterItsFirstReadWhileRunning(CiRunConclusion.Success));

      [XF] public void the_wait_exits_with_0() => Outcome.Wait!.ExitCode.Must().Be(0);

      [XF] public void the_wait_says_that_the_run_passed_and_so_does_this_one() =>
         WaitPrinted.Must().Contain($"CI run {UrlOfRun(1)}, of commit {Outcome.Commit} on main, which this run relies on, passed: so does this run, as its commit is the same to CI.");
   }

   public class and_then_fails : When_an_earlier_CI_run_of_the_commit_is_still_running
   {
      protected override TimeSpan LongestWait => TheLongestWaitOfARunThatEnds;

      public and_then_fails() => Given(_ => _earlierRun.CompleteAfterItsFirstReadWhileRunning(CiRunConclusion.Failure));

      [XF] public void the_wait_exits_with_1() => Outcome.Wait!.ExitCode.Must().Be(1);

      [XF] public void the_failure_names_the_run_and_its_conclusion() =>
         WaitPrinted.Must().Contain($"::error::CI run {UrlOfRun(1)}, of commit {Outcome.Commit} on main, which this run relies on, concluded failure: this run fails with it, as its commit is the same to CI.");
   }

   public class and_then_is_cancelled : When_an_earlier_CI_run_of_the_commit_is_still_running
   {
      protected override TimeSpan LongestWait => TheLongestWaitOfARunThatEnds;

      public and_then_is_cancelled() => Given(_ => _earlierRun.CompleteAfterItsFirstReadWhileRunning(CiRunConclusion.Cancelled));

      [XF] public void the_wait_exits_with_1() => Outcome.Wait!.ExitCode.Must().Be(1);

      [XF] public void the_failure_names_the_run_and_its_conclusion() =>
         WaitPrinted.Must().Contain($"::error::CI run {UrlOfRun(1)}, of commit {Outcome.Commit} on main, which this run relies on, concluded cancelled: this run fails with it, as its commit is the same to CI.");
   }
}
