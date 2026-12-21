namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A package in a <see cref="ReleaseRepository"/>, laid out as Compze's are: its project folder, <c>src/&lt;PackageId&gt;</c>, with its<br/>
/// project file, its <c>CHANGELOG.md</c>, and a source file. It is at Compze's one version, unless its project file states one of its<br/>
/// own, as before one version. Its members change those files, as a developer would; the scenario commits the changes.
/// </summary>
public sealed class ScenarioPackage
{
   readonly ReleaseRepository _repository;

   internal ScenarioPackage(ReleaseRepository repository, string id, string? independentVersion)
   {
      _repository = repository;
      Id = id;
      _repository.WriteFile(ProjectFile,
                            [
                               """<Project Sdk="Microsoft.NET.Sdk">""",
                               "  <PropertyGroup>",
                               "    <TargetFramework>net11.0</TargetFramework>",
                               ..independentVersion is null ? Array.Empty<string>() : [$"    <Version>{independentVersion}</Version>"],
                               "  </PropertyGroup>",
                               "</Project>"
                            ]);
      _repository.WriteFile(Changelog, $"# {id}", "", $"## {independentVersion ?? repository.Version}", "", "- The first release.");
      ChangeCode();
   }

   public string Id { get; }

   /// <summary>The package's project folder, <c>src/&lt;PackageId&gt;</c>.</summary>
   public string ProjectFolder => $"src/{Id}";

   /// <summary>The package's project file, from the repository's root.</summary>
   public string ProjectFile => $"{ProjectFolder}/{Id}.csproj";

   /// <summary>The package's changelog, from the repository's root.</summary>
   public string Changelog => $"{ProjectFolder}/CHANGELOG.md";

   /// <summary>Changes the package's code: a file it ships.</summary>
   public void ChangeCode() =>
      _repository.WriteFile($"{ProjectFolder}/Code.cs", $"public static class {Id.Replace('.', '_')} {{ public static string Revision => \"{Guid.NewGuid()}\"; }}");

   /// <summary>Writes <paramref name="lines"/> to the source file <paramref name="fileName"/> in the package's project folder: code of the package's, such as its public API.</summary>
   public void WriteSourceFile(string fileName, params string[] lines) => _repository.WriteFile($"{ProjectFolder}/{fileName}", lines);

   /// <summary>
   /// Adds a changelog entry that awaits the package's next release, as a file of its own under <c>changelog-entries</c>, named to come<br/>
   /// after those added before it.
   /// </summary>
   public void AddChangelogEntry(string entry)
   {
      var entriesFolder = Path.Combine(_repository.Root, ProjectFolder, "changelog-entries");
      var entriesBefore = Directory.Exists(entriesFolder) ? Directory.GetFiles(entriesFolder, "*.md").Length : 0;
      _repository.WriteFile($"{ProjectFolder}/changelog-entries/{entriesBefore + 1:D4}.md", entry);
   }

   /// <summary>Adds an entry to the section of <paramref name="version"/> in the package's changelog, the last entry in it.</summary>
   public void AddChangelogEntryUnder(string version, string entry) =>
      AddEntryToSection(ChangelogLines().FindIndex(line => line == $"## {version}"), entry);

   /// <summary>Adds a section for <paramref name="version"/>, holding <paramref name="entries"/>, above the changelog's top section.</summary>
   public void AddChangelogSection(string version, params string[] entries)
   {
      var lines = ChangelogLines();
      lines.InsertRange(lines.FindIndex(IsHeading), [$"## {version}", "", ..entries, ""]);
      _repository.WriteFile(Changelog, [..lines]);
   }

   void AddEntryToSection(int heading, string entry)
   {
      if(heading < 0) throw new InvalidOperationException($"The scenario adds an entry to a section {Changelog} doesn't have.");
      var lines = ChangelogLines();
      var nextHeading = lines.FindIndex(heading + 1, IsHeading);
      var end = nextHeading < 0 ? lines.Count : nextHeading;
      var entries = lines[(heading + 1)..end].SkipWhile(string.IsNullOrWhiteSpace).Reverse().SkipWhile(string.IsNullOrWhiteSpace).Reverse();
      lines.RemoveRange(heading + 1, end - heading - 1);
      lines.InsertRange(heading + 1, ["", ..entries, entry, ..nextHeading < 0 ? Array.Empty<string>() : [""]]);
      _repository.WriteFile(Changelog, [..lines]);
   }

   static bool IsHeading(string line) => line.StartsWith("## ", StringComparison.Ordinal);

   List<string> ChangelogLines() => [.._repository.ReadFile(Changelog).TrimEnd('\n').Split('\n')];
}
