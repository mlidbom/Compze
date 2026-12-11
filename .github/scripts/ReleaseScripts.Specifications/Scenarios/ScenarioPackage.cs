using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A package in a <see cref="ReleaseRepository"/>, laid out as Compze's are: its project folder, <c>src/&lt;PackageId&gt;</c>, with its<br/>
/// project file, which states its <see cref="Version"/>, its <c>CHANGELOG.md</c>, and a source file. Its members change those files, as<br/>
/// a developer would; the scenario commits the changes.
/// </summary>
public sealed partial class ScenarioPackage
{
   readonly ReleaseRepository _repository;

   internal ScenarioPackage(ReleaseRepository repository, string id, string version)
   {
      _repository = repository;
      Id = id;
      _repository.WriteFile(ProjectFile,
                            """<Project Sdk="Microsoft.NET.Sdk">""",
                            "  <PropertyGroup>",
                            "    <TargetFramework>net11.0</TargetFramework>",
                            $"    <Version>{version}</Version>",
                            "  </PropertyGroup>",
                            "</Project>");
      _repository.WriteFile(Changelog, $"# {id}", "", $"## {version}", "", "- The first release.");
      ChangeCode();
   }

   public string Id { get; }

   /// <summary>The package's project folder, <c>src/&lt;PackageId&gt;</c>.</summary>
   public string ProjectFolder => $"src/{Id}";

   /// <summary>The package's project file, from the repository's root.</summary>
   public string ProjectFile => $"{ProjectFolder}/{Id}.csproj";

   /// <summary>The package's changelog, from the repository's root.</summary>
   public string Changelog => $"{ProjectFolder}/CHANGELOG.md";

   /// <summary>The version the package's project file states.</summary>
   public string Version => VersionElement().Match(_repository.ReadFile(ProjectFile)).Groups[1].Value;

   /// <summary>The release tag of the package's <see cref="Version"/> as Compze tags its releases, <c>&lt;PackageId&gt;/v&lt;Version&gt;</c>.</summary>
   public string ReleaseTag => $"{Id}/v{Version}";

   /// <summary>Changes the package's code: a file it ships.</summary>
   public void ChangeCode() =>
      _repository.WriteFile($"{ProjectFolder}/Code.cs", $"public static class {Id.Replace('.', '_')} {{ public static string Revision => \"{Guid.NewGuid()}\"; }}");

   /// <summary>Writes <paramref name="lines"/> to the source file <paramref name="fileName"/> in the package's project folder: code of the package's, such as its public API.</summary>
   public void WriteSourceFile(string fileName, params string[] lines) => _repository.WriteFile($"{ProjectFolder}/{fileName}", lines);

   /// <summary>Changes the package's documentation, in its <c>_docs</c> and <c>dev_docs</c> folders, which its package doesn't ship.</summary>
   public void ChangeDocumentation()
   {
      _repository.WriteFile($"{ProjectFolder}/_docs/index.md", $"# {Id}", "", Guid.NewGuid().ToString());
      _repository.WriteFile($"{ProjectFolder}/dev_docs/design.md", $"# The design of {Id}", "", Guid.NewGuid().ToString());
   }

   /// <summary>Adds an entry to the top section of the package's changelog, the last one in it.</summary>
   public void AddChangelogEntry(string entry)
   {
      var lines = ChangelogLines();
      var topSection = lines.FindIndex(line => line.StartsWith("## ", StringComparison.Ordinal));
      var nextSection = lines.FindIndex(topSection + 1, line => line.StartsWith("## ", StringComparison.Ordinal));
      var afterTheLastEntry = (nextSection < 0 ? lines.Count : nextSection);
      while(lines[afterTheLastEntry - 1].Length == 0) afterTheLastEntry--;
      lines.Insert(afterTheLastEntry, entry);
      _repository.WriteFile(Changelog, [..lines]);
   }

   /// <summary>Adds a section for <paramref name="version"/>, holding <paramref name="entries"/>, above the changelog's top section.</summary>
   public void AddChangelogSection(string version, params string[] entries)
   {
      var lines = ChangelogLines();
      lines.InsertRange(lines.FindIndex(line => line.StartsWith("## ", StringComparison.Ordinal)), [$"## {version}", "", ..entries, ""]);
      _repository.WriteFile(Changelog, [..lines]);
   }

   /// <summary>Sets the version the package's project file states.</summary>
   public void SetVersion(string version) => ChangeProject(project => project.Descendants("Version").Single().Value = version);

   /// <summary>References <paramref name="package"/>'s project, which gives the package a dependency on it at the version that project states.</summary>
   public void ReferenceProjectOf(ScenarioPackage package) => AddItem(new XElement("ProjectReference", new XAttribute("Include", $@"..\{package.Id}\{package.Id}.csproj")));

   /// <summary>References the package <paramref name="id"/> at <paramref name="version"/>, which a property may give, such as <c>$(CompzeThreadingVersion)</c>.</summary>
   public void ReferencePackage(string id, string version) => AddItem(new XElement("PackageReference", new XAttribute("Include", id), new XAttribute("Version", version)));

   /// <summary>References the package <paramref name="id"/> at <paramref name="version"/> with all its assets private: a dependency its package doesn't ship.</summary>
   public void ReferencePackagePrivately(string id, string version) =>
      AddItem(new XElement("PackageReference", new XAttribute("Include", id), new XAttribute("Version", version), new XAttribute("PrivateAssets", "all")));

   /// <summary>
   /// Adds a project of the package's own beside it that is no package, <c>src/&lt;PackageId&gt;.Analyzers</c>, stating no version, and<br/>
   /// references it with all its assets private, as Compze.Teventive references its analyzers' project to pack them: a project its<br/>
   /// package doesn't depend on.
   /// </summary>
   public void ReferencePrivatelyAProjectThatIsNoPackage()
   {
      var project = $"{Id}.Analyzers";
      _repository.WriteFile($"{PrivatelyReferencedProjectFolder}/{project}.csproj",
                            """<Project Sdk="Microsoft.NET.Sdk">""",
                            "  <PropertyGroup>",
                            "    <TargetFramework>netstandard2.0</TargetFramework>",
                            "    <IsPackable>false</IsPackable>",
                            "  </PropertyGroup>",
                            "</Project>");
      AddItem(new XElement("ProjectReference", new XAttribute("Include", $@"..\{project}\{project}.csproj"), new XAttribute("ReferenceOutputAssembly", "false"), new XAttribute("PrivateAssets", "all")));
   }

   /// <summary>The folder of the project that <see cref="ReferencePrivatelyAProjectThatIsNoPackage"/> adds, <c>src/&lt;PackageId&gt;.Analyzers</c>.</summary>
   public string PrivatelyReferencedProjectFolder => $"src/{Id}.Analyzers";

   /// <summary>
   /// Changes the code of the project that <see cref="ReferencePrivatelyAProjectThatIsNoPackage"/> adds: a file the package ships, as<br/>
   /// what that project builds is in the package itself, as Compze.Teventive's analyzers are.
   /// </summary>
   public void ChangeTheCodeOfTheProjectItReferencesPrivately() =>
      _repository.WriteFile($"{PrivatelyReferencedProjectFolder}/Code.cs", $"public static class {Id.Replace('.', '_')}_Analyzers {{ public static string Revision => \"{Guid.NewGuid()}\"; }}");

   /// <summary>Stops referencing <paramref name="id"/>, whether as a project or as a package.</summary>
   public void StopReferencing(string id) =>
      ChangeProject(project => project.Descendants()
                                      .Where(item => item.Name == "PackageReference" && (string?)item.Attribute("Include") == id
                                                  || item.Name == "ProjectReference" && Path.GetFileNameWithoutExtension(((string)item.Attribute("Include")!).Replace('\\', '/')) == id)
                                      .Remove());

   /// <summary>Grants <paramref name="package"/> InternalsVisibleTo: it uses the internals of this package, so its package requires this one's exact version.</summary>
   public void GrantInternalsVisibleTo(ScenarioPackage package) => AddItem(new XElement("InternalsVisibleTo", new XAttribute("Include", package.Id)));

   void AddItem(XElement item) => ChangeProject(project => project.Root!.Add(new XElement("ItemGroup", item)));

   void ChangeProject(Action<XDocument> change)
   {
      var project = XDocument.Parse(_repository.ReadFile(ProjectFile));
      change(project);
      var text = new StringBuilder();
      using(var writer = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true, Indent = true, NewLineChars = Environment.NewLine })) project.Save(writer);
      _repository.WriteFile(ProjectFile, text.ToString());
   }

   List<string> ChangelogLines() => [.._repository.ReadFile(Changelog).TrimEnd('\n').Split('\n')];

   [GeneratedRegex("<Version>([^<]+)</Version>")] private static partial Regex VersionElement();
}
