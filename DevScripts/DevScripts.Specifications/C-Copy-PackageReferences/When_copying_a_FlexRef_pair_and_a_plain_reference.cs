using System.Xml.Linq;
using Compze.Must;
using Compze.xUnitBDD;

namespace DevScripts.Specifications.C_Copy_PackageReferences;

public class When_copying_a_FlexRef_pair_and_a_plain_reference : DevScriptsCommandSpecification
{
   const string Source = "src/Library/Library.csproj";
   const string Target = "tools/nested/App/App.csproj";
   const string PackageCondition = """'$(UsePackageReference_Core)' == 'true'""";
   const string ProjectCondition = """'$(UsePackageReference_Core)' != 'true'""";

   public When_copying_a_FlexRef_pair_and_a_plain_reference() => Given(repository =>
   {
      repository.WriteFile(Source,
                           "<Project>",
                           "  <!-- Core — flex reference -->",
                           $"""  <ItemGroup Condition="{PackageCondition}"><PackageReference Include="Core" Version="*-*" /></ItemGroup>""",
                           $"""  <ItemGroup Condition="{ProjectCondition}"><ProjectReference Include="..\Core\Core.csproj" /></ItemGroup>""",
                           """  <ItemGroup><PackageReference Include="Analyzer"><PrivateAssets>all</PrivateAssets></PackageReference></ItemGroup>""",
                           "</Project>");
      repository.WriteFile(Target, "<Project />");
   });

   protected override string CommandLine => $"1..2 | ForEach-Object {{ C-Copy-PackageReferences -SourceCsprojPath '{Source}' -TargetCsprojPath '{Target}' }}";

   XElement TargetProject => XElement.Parse(TextOf(Target));

   [XF] public void copying_twice_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void the_target_has_one_FlexRef_comment() => TargetProject.Nodes().OfType<XComment>().Select(it => it.Value.Trim()).Must().SequenceEqual(["Core — flex reference"]);

   [XF] public void the_package_half_retains_its_condition_and_version() =>
      TargetProject.Descendants("PackageReference").Where(it => (string?)it.Attribute("Include") == "Core")
                   .Select(it => ((string?)it.Parent!.Attribute("Condition"), (string?)it.Attribute("Version"))).Must().SequenceEqual([(PackageCondition, "*-*")]);

   [XF] public void the_project_half_retains_its_condition_and_points_to_the_same_csproj_from_the_target() =>
      TargetProject.Descendants("ProjectReference").Select(it => ((string?)it.Parent!.Attribute("Condition"), (string?)it.Attribute("Include")))
                   .Must().SequenceEqual([(ProjectCondition, @"..\..\..\src\Core\Core.csproj")]);

   [XF] public void the_plain_package_reference_retains_its_metadata_in_an_unconditional_item_group() =>
      TargetProject.Descendants("PackageReference").Where(it => (string?)it.Attribute("Include") == "Analyzer")
                   .Select(it => ((string?)it.Parent!.Attribute("Condition"), (string?)it.Element("PrivateAssets"))).Must().SequenceEqual([(null, "all")]);
}
