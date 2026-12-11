// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;

namespace ReleaseScripts.Specifications.UpgradeReport;

/// <summary>
/// Compze released Compze.Library 1.0.0, 1.1.0 and 1.2.0. The consumer manages its versions centrally, with transitive pinning, from two<br/>
/// Directory.Packages.props, as Deskmancer's MachineLoad has one of its own: the root's pins Compze.Library at 1.0.0 for App, and<br/>
/// Tool/Directory.Packages.props at 1.1.0 for Tool.
/// </summary>
public class When_projects_take_their_versions_from_several_Directory_Packages_props : UpgradeReportSpecification
{
   public When_projects_take_their_versions_from_several_Directory_Packages_props() => Given(repository =>
   {
      var library = repository.AddPackage("Compze.Library");
      repository.Commit("Add the library");
      repository.Release(library);
      foreach(var (version, entry) in new[] { ("1.1.0", "- Adds a greeting."), ("1.2.0", "- Adds a farewell.") })
      {
         library.SetVersion(version);
         library.AddChangelogSection(version, entry);
         repository.Commit($"Release Compze.Library {version}");
         repository.Release(library);
      }

      Consumer.WritePackagesProps("", withTransitivePinning: true, ("Compze.Library", "1.0.0"));
      Consumer.WritePackagesProps("Tool", withTransitivePinning: true, ("Compze.Library", "1.1.0"));
      Consumer.AddProject("App/App.csproj").ReferencePackage("Compze.Library");
      Consumer.AddProject("Tool/Tool.csproj").ReferencePackage("Compze.Library");
   });

   [XF] public void it_names_the_Directory_Packages_props_each_project_takes_its_versions_from() =>
      Outcome.Section("How the solution sets its Compze versions").Must().Contain(Lines("Its projects take their versions from 2 Directory.Packages.props files, each naming versions of its own:",
                                                                                         "  Directory.Packages.props: App",
                                                                                         "  Tool/Directory.Packages.props: Tool"));

   [XF] public void it_says_the_PackageVersion_line_that_names_the_older_version_and_to_raise_it_to_the_newer() =>
      Outcome.Section("Packages the projects resolve at different versions").Must().Contain(Lines("Compze.Library: 1.0.0, 1.1.0",
                                                                                                  "  1.0.0 in App: the version its PackageVersion line in Directory.Packages.props names.",
                                                                                                  "  Raise its PackageVersion line in Directory.Packages.props to 1.1.0."));

   [XF] public void the_upgrade_starts_from_the_oldest_version_they_name_and_raises_the_line_in_each_file() =>
      Outcome.Section("Compze.Library 1.0.0 -> 1.2.0").Must().Contain(Lines("== Compze.Library 1.0.0 -> 1.2.0 ==",
                                                                            "",
                                                                            "Raise its PackageVersion lines in Directory.Packages.props (1.0.0) and Tool/Directory.Packages.props (1.1.0) to 1.2.0."));

   [XF] public void the_upgrade_shows_the_changelog_from_the_oldest_version_they_name() =>
      Outcome.Section("Compze.Library 1.0.0 -> 1.2.0").Must().Contain(Lines("Its changelog from 1.0.0 to 1.2.0, as released:",
                                                                            "",
                                                                            "## 1.2.0",
                                                                            "",
                                                                            "- Adds a farewell.",
                                                                            "",
                                                                            "## 1.1.0",
                                                                            "",
                                                                            "- Adds a greeting."));
}
