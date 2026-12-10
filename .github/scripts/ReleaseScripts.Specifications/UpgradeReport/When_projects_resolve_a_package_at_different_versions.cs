// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.UpgradeReport;

/// <summary>
/// The consumer's projects resolve a package at two versions: App references the newer version, and Tool resolves the older one, held<br/>
/// there by another package, which requires it. The report's section on packages resolved at different versions then says whether a<br/>
/// release checked the package that holds the older version beside the newer version.
/// </summary>
public abstract class When_projects_resolve_a_package_at_different_versions : UpgradeReportSpecification
{
   const string DifferentVersions = "Packages the projects resolve at different versions";

   /// <summary>
   /// Compze.Utilities released Compze.Threading 1.0.0, then Compze.Must 1.0.0, which requires it, then Compze.Threading 1.1.0, whose<br/>
   /// release recorded that its binding check checked Compze.Must at 1.0.0, as Compze.Threading.Interprocess 0.21.0-alpha's checked<br/>
   /// Compze.Must 0.14.0-alpha. App references Compze.Threading 1.1.0 and Compze.Must 1.0.0, Tool only Compze.Must 1.0.0.
   /// </summary>
   public class held_back_by_a_package_a_Compze_Utilities_release_checked_beside_the_newer_version : When_projects_resolve_a_package_at_different_versions
   {
      public held_back_by_a_package_a_Compze_Utilities_release_checked_beside_the_newer_version() => Given(repository =>
      {
         var utilities = repository.AddOtherReleaseRepository("Compze.Utilities");
         var threading = utilities.AddPackage("Compze.Threading");
         utilities.Commit("Add Compze.Threading");
         utilities.Release("Compze.Threading/v1.0.0", threading);
         var must = utilities.AddPackage("Compze.Must");
         must.ReferenceProjectOf(threading);
         utilities.Commit("Add Compze.Must");
         utilities.Release("Compze.Must/v1.0.0", must);
         threading.SetVersion("1.1.0");
         threading.AddChangelogSection("1.1.0", "- Faster locks.");
         utilities.Commit("Release Compze.Threading 1.1.0");
         utilities.Release("Compze.Threading/v1.1.0", threading);
         utilities.RecordTheVersionsTheBindingCheckChecked("Compze.Threading/v1.1.0",
                                                          thisRelease: new Dictionary<string, string> { ["Compze.Threading"] = "1.1.0" },
                                                          published: new Dictionary<string, string> { ["Compze.Must"] = "1.0.0" });

         var app = Consumer.AddProject("App/App.csproj");
         app.ReferencePackage("Compze.Threading", "1.1.0");
         app.ReferencePackage("Compze.Must", "1.0.0");
         Consumer.AddProject("Tool/Tool.csproj").ReferencePackage("Compze.Must", "1.0.0");
      });

      [XF] public void it_says_which_package_holds_the_older_version_where() =>
         Outcome.Section(DifferentVersions).Must().Contain(Lines("Compze.Threading: 1.0.0, 1.1.0",
                                                                 "  1.0.0 in Tool: only through other packages, held there by Compze.Must 1.0.0, which requires it.",
                                                                 "    Tool -> Compze.Must 1.0.0 -> Compze.Threading 1.0.0"));

      [XF] public void it_says_the_release_of_the_newer_version_checked_the_package_that_holds_the_older_one_beside_it() =>
         Outcome.Section(DifferentVersions).Must().Contain("  Where Compze.Must 1.0.0 runs beside Compze.Threading 1.1.0, it runs against a version it wasn't built against. The release of Compze.Threading 1.1.0 checked that pair.");
   }

   /// <summary>
   /// Compze.DbPool released Compze.DbPool and Compze.DbPool.MySql, which uses its internals and so requires its exact version, together at<br/>
   /// 1.0.0 and then at 1.1.0, as its releases check them together. App references Compze.DbPool 1.1.0, Tool Compze.DbPool.MySql 1.0.0.
   /// </summary>
   public class held_back_by_a_package_no_release_checked_beside_the_newer_version : When_projects_resolve_a_package_at_different_versions
   {
      public held_back_by_a_package_no_release_checked_beside_the_newer_version() => Given(repository =>
      {
         var dbPoolRepository = repository.AddOtherReleaseRepository("Compze.DbPool");
         dbPoolRepository.WriteFile(".github/scripts/check_the_release.py", "# Checks the packages of the release together.");
         var dbPool = dbPoolRepository.AddPackage("Compze.DbPool");
         var mySql = dbPoolRepository.AddPackage("Compze.DbPool.MySql");
         mySql.ReferenceProjectOf(dbPool);
         dbPool.GrantInternalsVisibleTo(mySql);
         dbPoolRepository.Commit("Add Compze.DbPool");
         dbPoolRepository.Release("v1.0.0", dbPool, mySql);
         foreach(var package in new[] { dbPool, mySql })
         {
            package.SetVersion("1.1.0");
            package.AddChangelogSection("1.1.0", "- Faster leases.");
         }
         dbPoolRepository.Commit("Release 1.1.0");
         dbPoolRepository.Release("v1.1.0", dbPool, mySql);

         Consumer.AddProject("App/App.csproj").ReferencePackage("Compze.DbPool", "1.1.0");
         Consumer.AddProject("Tool/Tool.csproj").ReferencePackage("Compze.DbPool.MySql", "1.0.0");
      });

      [XF] public void it_says_no_release_checked_the_package_that_holds_the_older_version_beside_the_newer_one() =>
         Outcome.Section(DifferentVersions).Must().Contain("  Where Compze.DbPool.MySql 1.0.0 runs beside Compze.DbPool 1.1.0, it runs against a version it wasn't built against, and no release has checked that pair.");

      [XF] public void it_says_why_in_a_sentence_for_each_reason_and_which_version_of_the_other_package_the_release_of_each_checked() =>
         Outcome.Section(DifferentVersions).Must().Contain(Lines("  Where Compze.DbPool.MySql 1.0.0 runs beside Compze.DbPool 1.1.0, it runs against a version it wasn't built against, and no release has checked that pair.",
                                                                 "    Compze's releases check only the newest version of each package Compze builds, beside the newest of every other. " +
                                                                 "Compze.DbPool.MySql 1.0.0 isn't its package's newest version. " +
                                                                 "Compze.DbPool is released from https://github.com/mlidbom/Compze.DbPool. " +
                                                                 "The release of Compze.DbPool.MySql 1.0.0 checked Compze.DbPool at 1.0.0. " +
                                                                 "The release of Compze.DbPool 1.1.0 checked Compze.DbPool.MySql at 1.1.0."));
   }
}
