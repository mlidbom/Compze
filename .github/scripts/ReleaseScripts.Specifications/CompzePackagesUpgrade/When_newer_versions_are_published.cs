using Compze.Must;
using Compze.xUnitBDD;

namespace ReleaseScripts.Specifications.CompzePackagesUpgrade;

/// <summary>
/// Compze released Compze.Library 1.0.0, 1.1.0 and 1.2.0, then committed a section for 1.3.0 to its changelog, unreleased; Compze.Other<br/>
/// 1.0.0 and 2.0.0; and Compze.Trial 1.0.0. The consumer manages its versions centrally, with transitive pinning, from two<br/>
/// Directory.Packages.props, as Deskmancer's MachineLoad has one of its own: the root's names Compze.Library 1.0.0, Compze.Other 1.0.0 and<br/>
/// Compze.Trial 2.0.0-trial.1, a trial build no feed has, which no project references; Tool/Directory.Packages.props names Compze.Library<br/>
/// 1.1.0.
/// </summary>
public class When_newer_versions_are_published : CompzePackagesUpgradeSpecification
{
   public When_newer_versions_are_published() => Given(repository =>
   {
      var library = repository.AddPackage("Compze.Library");
      var other = repository.AddPackage("Compze.Other");
      var trial = repository.AddPackage("Compze.Trial");
      repository.Commit("Add the packages");
      repository.Release(library, other, trial);
      foreach(var (version, entry) in new[] { ("1.1.0", "- Adds a greeting."), ("1.2.0", "- Adds a farewell.") })
      {
         library.SetVersion(version);
         library.AddChangelogSection(version, entry);
         repository.Commit($"Release Compze.Library {version}");
         repository.Release(library);
      }
      other.SetVersion("2.0.0");
      other.AddChangelogSection("2.0.0", "- Renames everything.");
      repository.Commit("Release Compze.Other 2.0.0");
      repository.Release(other);
      library.SetVersion("1.3.0");
      library.AddChangelogSection("1.3.0", "- Adds a wave.");
      repository.Commit("Prepare Compze.Library 1.3.0");

      Consumer.WritePackagesProps("", withTransitivePinning: true, ("Compze.Library", "1.0.0"), ("Compze.Other", "1.0.0"), ("Compze.Trial", "2.0.0-trial.1"));
      Consumer.WritePackagesProps("Tool", withTransitivePinning: true, ("Compze.Library", "1.1.0"));
      var app = Consumer.AddProject("App/App.csproj");
      app.ReferencePackage("Compze.Library");
      app.ReferencePackage("Compze.Other");
      Consumer.AddProject("Tool/Tool.csproj").ReferencePackage("Compze.Library");
   });

   [XF] public void it_succeeds() => Outcome.Run.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void it_raises_each_line_of_the_root_Directory_Packages_props_to_the_newest_version() =>
      TextOf("Directory.Packages.props").Must().Satisfy(it => it.Contains(PackageVersionLine("Compze.Library", "1.2.0"), StringComparison.Ordinal)
                                                          && it.Contains(PackageVersionLine("Compze.Other", "2.0.0"), StringComparison.Ordinal));

   [XF] public void it_raises_the_line_of_the_other_Directory_Packages_props_to_the_newest_version() =>
      TextOf("Tool/Directory.Packages.props").Must().Contain(PackageVersionLine("Compze.Library", "1.2.0"));

   [XF] public void it_leaves_a_line_that_names_a_version_newer_than_every_published_one_as_it_is() =>
      TextOf("Directory.Packages.props").Must().Contain(PackageVersionLine("Compze.Trial", "2.0.0-trial.1"));

   [XF] public void it_prints_each_package_it_raised_from_the_oldest_version_a_line_named_to_the_newest() =>
      Printed.Must().Contain(Lines("Raised to their newest versions:",
                                   "  Compze.Library  1.0.0  ->  1.2.0",
                                   "  Compze.Other    1.0.0  ->  2.0.0"));

   [XF] public void it_prints_the_line_it_left_as_it_is() =>
      Printed.Must().Contain(Lines("Newer than every published version, so they stay as they are:",
                                   "  Compze.Trial  2.0.0-trial.1  in Directory.Packages.props"));

   [XF] public void it_prints_the_changelog_sections_after_the_oldest_version_a_line_named_up_to_the_newest() =>
      Printed.Must().Contain(Lines("== Compze.Library 1.0.0 -> 1.2.0 ==",
                                   "",
                                   "## 1.2.0",
                                   "",
                                   "- Adds a farewell.",
                                   "",
                                   "## 1.1.0",
                                   "",
                                   "- Adds a greeting."));

   [XF] public void it_prints_the_changelog_as_the_commit_that_built_the_newest_version_has_it_without_the_section_committed_since() =>
      Printed.Must().Satisfy(it => !it.Contains("- Adds a wave.", StringComparison.Ordinal));

   [XF] public void the_restore_resolves_the_newest_versions() =>
      TextOf("App/obj/project.assets.json").Must().Satisfy(it => it.Contains("\"Compze.Library/1.2.0\"", StringComparison.Ordinal)
                                                             && it.Contains("\"Compze.Other/2.0.0\"", StringComparison.Ordinal));
}
