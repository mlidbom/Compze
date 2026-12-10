// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;

namespace ReleaseScripts.Specifications.UpgradeReport;

/// <summary>
/// Compze.Utilities released Compze.Threading 1.0.0, and Compze.DbPool released Compze.DbPool 1.0.0, which requires it. Then Compze.Utilities<br/>
/// released Compze.Threading 1.1.0, whose release recorded that its binding check checked Compze.DbPool at 1.0.0, and Compze.DbPool<br/>
/// released Compze.DbPool 1.1.0, still built against Compze.Threading 1.0.0: Compze.DbPool's releases check no packages but their own. The<br/>
/// consumer's App references Compze.DbPool 1.1.0 and Compze.Threading 1.0.0, so the upgrade of Compze.Threading to 1.1.0 leaves<br/>
/// Compze.DbPool 1.1.0 behind, newer than the version the release of Compze.Threading 1.1.0 checked, as the release of Compze.Must 0.15.0-alpha<br/>
/// checked Compze.Internals.SystemCE at 0.24.0-internal, where the solution had 0.26.0-internal.
/// </summary>
public class When_an_upgrade_leaves_behind_a_package_newer_than_the_version_its_release_checked : UpgradeReportSpecification
{
   const string Upgrade = "Compze.Threading 1.0.0 -> 1.1.0";

   public When_an_upgrade_leaves_behind_a_package_newer_than_the_version_its_release_checked() => Given(repository =>
   {
      var utilities = repository.AddOtherReleaseRepository("Compze.Utilities");
      var threading = utilities.AddPackage("Compze.Threading");
      utilities.Commit("Add Compze.Threading");
      utilities.Release("Compze.Threading/v1.0.0", threading);

      var dbPoolRepository = repository.AddOtherReleaseRepository("Compze.DbPool");
      dbPoolRepository.WriteFile(".github/scripts/check_the_release.py", "# Checks the packages of the release together.");
      var dbPool = dbPoolRepository.AddPackage("Compze.DbPool");
      dbPool.ReferencePackage("Compze.Threading", "1.0.0");
      dbPoolRepository.Commit("Add Compze.DbPool");
      dbPoolRepository.Release("v1.0.0", dbPool);

      threading.SetVersion("1.1.0");
      threading.AddChangelogSection("1.1.0", "- Faster locks.");
      utilities.Commit("Release Compze.Threading 1.1.0");
      utilities.Release("Compze.Threading/v1.1.0", threading);
      utilities.RecordTheVersionsTheBindingCheckChecked("Compze.Threading/v1.1.0",
                                                       thisRelease: new Dictionary<string, string> { ["Compze.Threading"] = "1.1.0" },
                                                       published: new Dictionary<string, string> { ["Compze.DbPool"] = "1.0.0" });

      dbPool.SetVersion("1.1.0");
      dbPool.AddChangelogSection("1.1.0", "- Faster leases.");
      dbPoolRepository.Commit("Release 1.1.0");
      dbPoolRepository.Release("v1.1.0", dbPool);

      var app = Consumer.AddProject("App/App.csproj");
      app.ReferencePackage("Compze.DbPool", "1.1.0");
      app.ReferencePackage("Compze.Threading", "1.0.0");
   });

   [XF] public void it_marks_the_package_left_behind_unchecked() =>
      Outcome.Section(Upgrade).Must().Contain("  Unchecked, on public API only: Compze.DbPool 1.1.0, built against Compze.Threading 1.0.0, and no Compze.Utilities release checked it beside Compze.Threading 1.1.0.");

   [XF] public void it_says_the_release_checked_only_an_older_version_of_it_than_the_solution_has_and_that_it_knows_no_version_that_pairs() =>
      Outcome.Section(Upgrade).Must().Contain("    The release of Compze.Threading 1.1.0 checked it at 1.0.0, older than the solution's 1.1.0, so no release checked the pair at the versions the solution runs, and the report knows no version of it that pairs with the upgrade.");

   [XF] public void it_advises_no_downgrade_of_it() => Outcome.Section(Upgrade).Must().Satisfy(it => !it.Contains("upgrade it to that version too", StringComparison.Ordinal));
}
