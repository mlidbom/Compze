using System.Xml.Linq;
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

namespace ReleaseScripts.Specifications.CompzePackagesUpgrade;

public class When_a_solution_upgrade_encounters_pinned_and_conditional_references : CompzePackagesUpgradeSpecification
{
   const string Pinned = """
                         <Project Sdk="Microsoft.NET.Sdk">
                           <PropertyGroup><TargetFramework>net11.0</TargetFramework><ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally></PropertyGroup>
                           <ItemGroup>
                             <PackageReference Include="Compze.Old" Version="1.0.0" />
                             <PackageReference Include="Compze.New" Version="1.0.0" />
                           </ItemGroup>
                           <ItemGroup Condition="'$(Serializer)' == 'Historical'"><PackageReference Include="Compze.Old" /></ItemGroup>
                         </Project>
                         """;

   const string Outside = """<Project><ItemGroup><PackageReference Include="Compze.Old" /></ItemGroup></Project>""";
   const string OldOnly = """<PackageReference Include="Compze.Old" />""";
   const string NewOnly = """<PackageReference Include="Compze.New" />""";
   const string OldCondition = """'$(Serializer)' == ''""";
   const string NewCondition = """'$(Serializer)' == 'New'""";

   public When_a_solution_upgrade_encounters_pinned_and_conditional_references() => Given(repository =>
   {
      var old = repository.AddPackage("Compze.Old");
      var successor = repository.AddPackage("Compze.New");
      repository.Commit("Add both serializers");
      repository.Release(old, successor);
      repository.RecordTheRetirementOf(old, "Compze.New");

      Consumer.WritePackagesProps("", withTransitivePinning: false, ("Compze.Old", "1.0.0"), ("Compze.New", "1.0.0"));
      Consumer.WriteFile(Consumer.AddProject("Pinned/Pinned.csproj").Path, Pinned);
      WriteProject("Different", $"""<ItemGroup Condition="{OldCondition}">{OldOnly}</ItemGroup>""",
                                $"""<ItemGroup><PackageReference Include="Compze.New" Condition="{NewCondition}" /></ItemGroup>""");
      WriteProject("Same", $"""<ItemGroup Condition="{OldCondition}">{OldOnly}</ItemGroup>""",
                           $"""<ItemGroup><PackageReference Include="Compze.New" Condition="{OldCondition}" /></ItemGroup>""");
      WriteProject("Unconditional", $"""<ItemGroup Condition="{OldCondition}">{OldOnly}</ItemGroup>""", $"<ItemGroup>{NewOnly}</ItemGroup>");
      Consumer.WriteFile("Measurements/Outside.csproj", Outside);
      Consumer.WritePackagesProps("Measurements", withTransitivePinning: false, ("Compze.Old", "1.0.0"));

      Consumer.WritePackagesProps("Shared", withTransitivePinning: false, ("Compze.Old", "1.0.0"));
      Consumer.AddProject("Shared/Selected/Selected.csproj").ReferencePackage("Compze.Old");
      Consumer.WriteFile("Shared/Outside.csproj", Outside);

      Consumer.WriteFile("CentralConditions/Directory.Packages.props", "<Project>",
                         "<PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>",
                         $"""<ItemGroup Condition="{OldCondition}">{PackageVersionLine("Compze.Old", "1.0.0")}</ItemGroup>""",
                         $"""<ItemGroup Condition="{NewCondition}">{PackageVersionLine("Compze.New", "1.0.0")}</ItemGroup>""", "</Project>");
      Consumer.AddProject("CentralConditions/App.csproj").ReferencePackage("Compze.Old");
      Consumer.WriteFile("Solutions/Selected.slnx", Consumer.ReadFile("Consumer.slnx").Replace("Path=\"", "Path=\"../", StringComparison.Ordinal));

      void WriteProject(string folder, params string[] groups) =>
         Consumer.WriteFile(Consumer.AddProject($"{folder}/{folder}.csproj").Path,
                            ["""<Project Sdk="Microsoft.NET.Sdk">""", "<PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>", ..groups, "</Project>"]);
   });

   protected override UpgradeOfCompzePackagesRun Run(ScenarioRepository repository) => repository.RunUpgradeOfCompzePackages(Consumer, "Solutions/Selected.slnx");

   [XF] public void restoring_the_solution_still_resolves_the_retired_package_when_its_condition_holds() =>
      TextOf("Different/obj/project.assets.json").Must().Contain("\"Compze.Old/1.0.0\"");

   [XF] public void the_selected_solution_restores_successfully() => Outcome.Run.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void a_csproj_that_sets_its_own_Compze_versions_keeps_its_entire_text() => TextOf("Pinned/Pinned.csproj").Must().Be(Pinned + "\n");

   [XF] public void mutually_exclusive_group_and_item_conditions_keep_both_references() => ReferencesIn("Different").Must().SequenceEqual(["Compze.Old", "Compze.New"]);

   [XF] public void the_output_identifies_the_reference_left_in_place_and_why() =>
      Printed.Must().Contain("Compze.Old in Different/Different.csproj: Compze.New is present under a different or unknown condition.");

   [XF] public void a_successor_under_the_same_condition_replaces_the_retired_reference() => ReferencesIn("Same").Must().SequenceEqual(["Compze.New"]);

   [XF] public void an_unconditional_successor_replaces_a_conditional_retired_reference() => ReferencesIn("Unconditional").Must().SequenceEqual(["Compze.New"]);

   [XF] public void an_unpinned_csproj_outside_the_selected_solution_keeps_its_retired_reference() => TextOf("Measurements/Outside.csproj").Must().Be(Outside + "\n");

   [XF] public void the_central_versions_used_only_outside_the_selected_solution_stay_as_written() =>
      TextOf("Measurements/Directory.Packages.props").Must().Contain(PackageVersionLine("Compze.Old", "1.0.0"));

   [XF] public void a_shared_central_file_supplies_the_retired_version_to_the_excluded_csproj_and_the_successor_to_the_selected_csproj() =>
      XElement.Parse(TextOf("Shared/Directory.Packages.props")).Descendants("PackageVersion").Select(it => (string)it.Attribute("Include")!)
              .Order().Must().SequenceEqual(["Compze.New", "Compze.Old"]);

   [XF] public void a_reference_keeps_its_retired_package_when_the_successor_version_is_only_available_under_another_condition() =>
      TextOf("CentralConditions/obj/project.assets.json").Must().Contain("\"Compze.Old/1.0.0\"");

   IEnumerable<string> ReferencesIn(string folder) =>
      XElement.Parse(TextOf($"{folder}/{folder}.csproj")).Descendants("PackageReference").Select(it => (string)it.Attribute("Include")!);
}
