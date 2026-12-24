using System.Xml.Linq;
using Compze.Must;
using Compze.xUnitBDD;

namespace DevScripts.Specifications.C_Copy_PackageReferences;

/// <summary>Library references a package, with metadata, and Core, a sproj. C-Copy-PackageReferences copies its package references to App, which has none, twice.</summary>
public class When_a_sproj_s_package_references_are_copied_to_another : DevScriptsCommandSpecification
{
   const string Source = "src/Library/Library.csproj";
   const string Target = "tools/nested/App/App.csproj";

   public When_a_sproj_s_package_references_are_copied_to_another() => Given(repository =>
   {
      repository.WriteFile(Source,
                           "<Project>",
                           """  <ItemGroup><PackageReference Include="Analyzer" Version="1.2.3"><PrivateAssets>all</PrivateAssets></PackageReference></ItemGroup>""",
                           """  <ItemGroup><ProjectReference Include="..\Core\Core.csproj" /></ItemGroup>""",
                           "</Project>");
      repository.WriteFile(Target, "<Project />");
   });

   protected override string CommandLine => $"1..2 | ForEach-Object {{ C-Copy-PackageReferences -SourceCsprojPath '{Source}' -TargetCsprojPath '{Target}' }}";

   XElement TargetProject => XElement.Parse(TextOf(Target));

   [XF] public void copying_twice_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void the_target_references_the_package_once_with_its_version_and_metadata() =>
      TargetProject.Descendants("PackageReference")
                   .Select(it => ((string?)it.Attribute("Include"), (string?)it.Attribute("Version"), (string?)it.Element("PrivateAssets"))).Must().SequenceEqual([("Analyzer", "1.2.3", "all")]);

   [XF] public void the_target_does_not_reference_the_sproj() => TargetProject.Descendants("ProjectReference").Must().BeEmpty();
}
