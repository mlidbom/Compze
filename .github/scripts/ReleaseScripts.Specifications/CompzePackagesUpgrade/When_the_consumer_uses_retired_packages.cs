using Compze.Must;
using Compze.xUnitBDD;

namespace ReleaseScripts.Specifications.CompzePackagesUpgrade;

/// <summary>
/// Compze released Compze.Old, Compze.Gone and Compze.New 1.0.0, then Compze.New 2.0.0, and retired Compze.Old, which Compze.New replaced,<br/>
/// and Compze.Gone, which no one package replaced. The consumer manages its versions centrally, with transitive pinning, from two<br/>
/// Directory.Packages.props: the root's names Compze.Old and Compze.Gone 1.0.0 for App, which references both; Tool/Directory.Packages.props<br/>
/// names Compze.Old and Compze.New 1.0.0 for Tool, which references both.
/// </summary>
public class When_the_consumer_uses_retired_packages : CompzePackagesUpgradeSpecification
{
   const string WhatReplacedCompzeGone = "none: Compze.New, or a store of your own";

   public When_the_consumer_uses_retired_packages() => Given(repository =>
   {
      var old = repository.AddPackage("Compze.Old");
      var gone = repository.AddPackage("Compze.Gone");
      var @new = repository.AddPackage("Compze.New");
      repository.Commit("Add the packages");
      repository.Release(old, gone, @new);
      @new.SetVersion("2.0.0");
      @new.AddChangelogSection("2.0.0", "- Takes over from Compze.Old.");
      repository.Commit("Release Compze.New 2.0.0");
      repository.Release(@new);
      repository.RecordTheRetirementOf(old, "Compze.New");
      repository.RecordTheRetirementOf(gone, WhatReplacedCompzeGone);

      Consumer.WritePackagesProps("", withTransitivePinning: true, ("Compze.Old", "1.0.0"), ("Compze.Gone", "1.0.0"));
      Consumer.WritePackagesProps("Tool", withTransitivePinning: true, ("Compze.Old", "1.0.0"), ("Compze.New", "1.0.0"));
      var app = Consumer.AddProject("App/App.csproj");
      app.ReferencePackage("Compze.Old");
      app.ReferencePackage("Compze.Gone");
      var tool = Consumer.AddProject("Tool/Tool.csproj");
      tool.ReferencePackage("Compze.Old");
      tool.ReferencePackage("Compze.New");
   });

   [XF] public void it_succeeds() => Outcome.Run.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void the_line_of_a_retired_package_becomes_one_for_its_successor_at_its_newest_version() =>
      TextOf("Directory.Packages.props").Must().Satisfy(it => it.Contains(PackageVersionLine("Compze.New", "2.0.0"), StringComparison.Ordinal)
                                                          && !it.Contains("Compze.Old", StringComparison.Ordinal));

   [XF] public void where_a_Directory_Packages_props_names_the_successor_already_the_retired_package_s_line_goes() =>
      TextOf("Tool/Directory.Packages.props").Must().Satisfy(it => it.Contains(PackageVersionLine("Compze.New", "2.0.0"), StringComparison.Ordinal)
                                                               && !it.Contains("Compze.Old", StringComparison.Ordinal));

   [XF] public void a_sproj_s_reference_to_a_retired_package_becomes_one_to_its_successor() =>
      TextOf("App/App.csproj").Must().Satisfy(it => it.Contains("""<PackageReference Include="Compze.New" />""", StringComparison.Ordinal)
                                                 && !it.Contains("Compze.Old", StringComparison.Ordinal));

   [XF] public void where_a_sproj_references_the_successor_already_its_reference_to_the_retired_package_goes() =>
      TextOf("Tool/Tool.csproj").Must().Satisfy(it => it.Contains("""<PackageReference Include="Compze.New" />""", StringComparison.Ordinal)
                                                   && !it.Contains("Compze.Old", StringComparison.Ordinal));

   [XF] public void a_retired_package_that_no_one_package_replaced_keeps_its_line_and_its_references() =>
      new { PackagesProps = TextOf("Directory.Packages.props"), App = TextOf("App/App.csproj") }
         .Must().Satisfy(it => it.PackagesProps.Contains(PackageVersionLine("Compze.Gone", "1.0.0"), StringComparison.Ordinal)
                            && it.App.Contains("""<PackageReference Include="Compze.Gone" />""", StringComparison.Ordinal));

   [XF] public void it_prints_each_retired_package_it_replaced_and_the_newest_version_of_its_successor() =>
      Printed.Must().Contain(Lines("Replaced, as retired:",
                                   "  Compze.Old  ->  Compze.New  2.0.0"));

   [XF] public void it_prints_what_the_record_of_a_retired_package_that_no_one_package_replaced_says_to_use_instead() =>
      Printed.Must().Contain($"  Compze.Gone: {WhatReplacedCompzeGone}");
}
