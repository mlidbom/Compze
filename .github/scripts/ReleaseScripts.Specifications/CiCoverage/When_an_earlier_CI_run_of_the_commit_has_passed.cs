// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.CiCoverage;

/// <summary>
/// A CI run relies on an earlier CI run of its commit that has passed: it skips its test jobs, and waits for nothing. Run 1 passed.
/// </summary>
public class When_an_earlier_CI_run_of_the_commit_has_passed : CiCoverageSpecification
{
   public When_an_earlier_CI_run_of_the_commit_has_passed() => Given(repository => repository.AddCiRun().Complete(CiRunConclusion.Success));

   [XF] public void the_run_skips_its_test_jobs() => Outcome.SkipsItsTestJobs.Must().BeTrue();

   [XF] public void the_run_waits_for_no_run() => new { Outcome.RunItWaitsFor, WaitRan = Outcome.Wait is not null }.Must().Be(new { RunItWaitsFor = (long?)null, WaitRan = false });

   [XF] public void the_look_names_the_run_that_passed() =>
      LookPrinted.Must().Contain($"An earlier CI run of commit {Outcome.Commit} passed: {UrlOfRun(1)}. The commit is not tested again.");

   /// <summary>Run 2 is of a later commit that changed only documentation, which CI doesn't test, and is still running.</summary>
   public class and_a_later_CI_run_of_a_commit_the_same_to_CI_is_still_running : When_an_earlier_CI_run_of_the_commit_has_passed
   {
      public and_a_later_CI_run_of_a_commit_the_same_to_CI_is_still_running() => Given(repository =>
      {
         repository.WriteFile("README.md", "Documentation, which CI doesn't test.");
         repository.Commit("Document");
         repository.AddCiRun();
      });

      [XF] public void the_run_still_skips_its_test_jobs() => Outcome.SkipsItsTestJobs.Must().BeTrue();

      [XF] public void the_run_relies_on_the_run_that_passed_and_waits_for_no_run() =>
         new { Outcome.RunItWaitsFor, WaitRan = Outcome.Wait is not null }.Must().Be(new { RunItWaitsFor = (long?)null, WaitRan = false });

      [XF] public void the_look_names_the_run_that_passed_rather_than_the_one_still_running() =>
         LookPrinted.Must().Contain($"and an earlier CI run of that commit passed: {UrlOfRun(1)}. The commit is not tested again.");
   }
}
