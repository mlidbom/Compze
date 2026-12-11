// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;

namespace ReleaseScripts.Specifications.UpgradeReport;

/// <summary>
/// Compze released Compze.Library 1.0.0 and 1.1.0. The consumer's solution has App, which takes Compze.Library 1.0.0 from the root's<br/>
/// Directory.Packages.props. Files of the repository that the solution doesn't use name Compze.Library too: Scripts/Script.csproj, which<br/>
/// the solution doesn't contain, and which takes its version from the root's Directory.Packages.props; and<br/>
/// Legacy/Directory.Packages.props, at 0.9.0, which no project takes its versions from. Generated/Generated.csproj names it too, in a folder<br/>
/// git ignores, and so does each of those files' copy in a worktree of the repository nested in it, worktrees/feature.
/// </summary>
public class When_files_the_solution_does_not_use_name_Compze_versions : UpgradeReportSpecification
{
   const string OutsideTheSolution = "Compze versions outside the solution";

   public When_files_the_solution_does_not_use_name_Compze_versions() => Given(repository =>
   {
      var library = repository.AddPackage("Compze.Library");
      repository.Commit("Add the library");
      repository.Release(library);
      library.SetVersion("1.1.0");
      library.AddChangelogSection("1.1.0", "- Adds a greeting.");
      repository.Commit("Release Compze.Library 1.1.0");
      repository.Release(library);

      Consumer.WritePackagesProps("", withTransitivePinning: true, ("Compze.Library", "1.0.0"));
      Consumer.AddProject("App/App.csproj").ReferencePackage("Compze.Library");
      Consumer.AddProjectOutsideTheSolution("Scripts/Script.csproj").ReferencePackage("Compze.Library");
      Consumer.WritePackagesProps("Legacy", withTransitivePinning: true, ("Compze.Library", "0.9.0"));
      Consumer.Commit("Add the projects");
      Consumer.AddWorktree("worktrees/feature", "feature");
      Consumer.Ignore("Generated/");
      Consumer.AddProjectOutsideTheSolution("Generated/Generated.csproj").ReferencePackage("Compze.Library", "1.0.0");
   });

   [XF] public void the_overview_says_files_the_solution_does_not_use_name_Compze_versions() =>
      Printed.Must().Contain("Files of the repository that the solution doesn't use name Compze versions too: see the last section.");

   [XF] public void it_lists_a_Directory_Packages_props_no_project_of_the_solution_takes_its_versions_from_with_the_newest_version() =>
      Outcome.Section(OutsideTheSolution).Must().Contain(Lines("  Legacy/Directory.Packages.props, which no project of the solution takes its versions from:",
                                                               "    Compze.Library  0.9.0  -> 1.1.0, as in its upgrade above"));

   [XF] public void it_lists_a_sproj_the_solution_does_not_contain_with_the_version_from_the_Directory_Packages_props_it_takes_its_versions_from() =>
      Outcome.Section(OutsideTheSolution).Must().Contain(Lines("  Scripts/Script.csproj, which the solution doesn't contain, with versions from Directory.Packages.props:",
                                                               "    Compze.Library  1.0.0  -> 1.1.0, as in its upgrade above"));

   [XF] public void it_leaves_out_a_sproj_git_ignores() => Outcome.Section(OutsideTheSolution).Must().Satisfy(it => !it.Contains("Generated", StringComparison.Ordinal));

   [XF] public void it_leaves_out_the_files_of_a_worktree_nested_in_the_repository() => Outcome.Section(OutsideTheSolution).Must().Satisfy(it => !it.Contains("worktrees/", StringComparison.Ordinal));
}
