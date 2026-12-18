using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A package in a <see cref="ReleaseRepository"/>, laid out as Compze's are: its project folder, <c>src/&lt;PackageId&gt;</c>, with its<br/>
/// project file, its <c>CHANGELOG.md</c>, and a source file. Its <see cref="Version"/> is Compze's one version, unless its project file<br/>
/// states one of its own, as before one version. Its members change those files, as a developer would; the scenario commits the changes.
/// </summary>
public sealed partial class ScenarioPackage
{
   const string UnreleasedHeading = "## Unreleased";

   readonly ReleaseRepository _repository;

   internal ScenarioPackage(ReleaseRepository repository, string id, string? versionOfItsOwn)
   {
      _repository = repository;
      Id = id;
      _repository.WriteFile(ProjectFile,
                            [
                               """<Project Sdk="Microsoft.NET.Sdk">""",
                               "  <PropertyGroup>",
                               "    <TargetFramework>net11.0</TargetFramework>",
                               ..versionOfItsOwn is null ? Array.Empty<string>() : [$"    <Version>{versionOfItsOwn}</Version>"],
                               "  </PropertyGroup>",
                               "</Project>"
                            ]);
      _repository.WriteFile(Changelog,
                            [
                               $"# {id}",
                               "",
                               ..versionOfItsOwn is null ? [UnreleasedHeading, ""] : Array.Empty<string>(),
                               $"## {versionOfItsOwn ?? repository.Version}",
                               "",
                               "- The first release."
                            ]);
      ChangeCode();
   }

   public string Id { get; }

   /// <summary>The package's project folder, <c>src/&lt;PackageId&gt;</c>.</summary>
   public string ProjectFolder => $"src/{Id}";

   /// <summary>The package's project file, from the repository's root.</summary>
   public string ProjectFile => $"{ProjectFolder}/{Id}.csproj";

   /// <summary>The package's changelog, from the repository's root.</summary>
   public string Changelog => $"{ProjectFolder}/CHANGELOG.md";

   /// <summary>Whether the package's project file states a version of its own, as before Compze's one version.</summary>
   public bool HasAVersionOfItsOwn => VersionElement().IsMatch(_repository.ReadFile(ProjectFile));

   /// <summary>The version the package's project file states, or else Compze's one version.</summary>
   public string Version => HasAVersionOfItsOwn ? VersionElement().Match(_repository.ReadFile(ProjectFile)).Groups[1].Value : _repository.Version;

   /// <summary>The release tag of the package's <see cref="Version"/> as Compze tags its releases, <c>&lt;PackageId&gt;/v&lt;Version&gt;</c>.</summary>
   public string ReleaseTag => $"{Id}/v{Version}";

   /// <summary>Changes the package's code: a file it ships.</summary>
   public void ChangeCode() =>
      _repository.WriteFile($"{ProjectFolder}/Code.cs", $"public static class {Id.Replace('.', '_')} {{ public static string Revision => \"{Guid.NewGuid()}\"; }}");

   /// <summary>Writes <paramref name="lines"/> to the source file <paramref name="fileName"/> in the package's project folder: code of the package's, such as its public API.</summary>
   public void WriteSourceFile(string fileName, params string[] lines) => _repository.WriteFile($"{ProjectFolder}/{fileName}", lines);

   /// <summary>Adds an entry to the top section of the package's changelog, its <c>## Unreleased</c> section if it has one, the last entry in it.</summary>
   public void AddChangelogEntry(string entry) => AddEntryToSection(ChangelogLines().FindIndex(IsAHeading), entry);

   /// <summary>Adds an entry to the section of <paramref name="version"/> in the package's changelog, the last entry in it.</summary>
   public void AddChangelogEntryUnder(string version, string entry) =>
      AddEntryToSection(ChangelogLines().FindIndex(line => line == $"## {version}"), entry);

   /// <summary>Adds a section for <paramref name="version"/>, holding <paramref name="entries"/>, above the changelog's top section for a version.</summary>
   public void AddChangelogSection(string version, params string[] entries)
   {
      var lines = ChangelogLines();
      lines.InsertRange(lines.FindIndex(line => IsAHeading(line) && line != UnreleasedHeading), [$"## {version}", "", ..entries, ""]);
      _repository.WriteFile(Changelog, [..lines]);
   }

   /// <summary>Sets the version the package's project file states, which it must state, as before Compze's one version.</summary>
   public void SetVersion(string version) => ChangeProject(project => project.Descendants("Version").Single().Value = version);

   void AddEntryToSection(int heading, string entry)
   {
      if(heading < 0) throw new InvalidOperationException($"The scenario adds an entry to a section {Changelog} doesn't have.");
      var lines = ChangelogLines();
      var nextHeading = lines.FindIndex(heading + 1, IsAHeading);
      var end = nextHeading < 0 ? lines.Count : nextHeading;
      var entries = lines[(heading + 1)..end].SkipWhile(string.IsNullOrWhiteSpace).Reverse().SkipWhile(string.IsNullOrWhiteSpace).Reverse();
      lines.RemoveRange(heading + 1, end - heading - 1);
      lines.InsertRange(heading + 1, ["", ..entries, entry, ..nextHeading < 0 ? Array.Empty<string>() : [""]]);
      _repository.WriteFile(Changelog, [..lines]);
   }

   static bool IsAHeading(string line) => line.StartsWith("## ", StringComparison.Ordinal);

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
