using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace DevScripts.Specifications.Scenarios;

/// <summary>
/// A sproj of a <see cref="ScenarioRepository"/>, laid out as Compze's are: its folder, <c>src/&lt;Name&gt;</c> or <c>test/&lt;Name&gt;</c>,<br/>
/// with its project file, which sets a property, as every one of Compze's does, and its code file, <c>&lt;Name&gt;.cs</c>. Its code is a class, <c>&lt;Name&gt;.Code</c>, whose methods call those of<br/>
/// the sprojs it uses, the internal ones of those whose internals it uses: so the solution builds only while each reference, and<br/>
/// each grant of access to internals, points where it should. Its members change its files, as a developer would; the scenario<br/>
/// commits the changes.
/// </summary>
public sealed class ScenarioSproj
{
   readonly ScenarioRepository _repository;
   readonly List<ScenarioSproj> _sprojsWhoseCodeItUses = [];
   readonly List<ScenarioSproj> _sprojsWhoseInternalsItUses = [];

   internal ScenarioSproj(ScenarioRepository repository, string name, string parentFolder, string solutionFolder)
   {
      _repository = repository;
      Name = name;
      Folder = $"{parentFolder}/{name}";
      SolutionFolder = solutionFolder;
      _repository.WriteFile(ProjectFile, """<Project Sdk="Microsoft.NET.Sdk">""", "  <PropertyGroup>", "    <Nullable>enable</Nullable>", "  </PropertyGroup>", "</Project>");
      WriteCode();
   }

   /// <summary>The sproj's name, which is its assembly's, and its code's namespace.</summary>
   public string Name { get; }

   /// <summary>The sproj's folder, from the repository's root: <c>src/&lt;Name&gt;</c> or <c>test/&lt;Name&gt;</c>.</summary>
   public string Folder { get; }

   /// <summary>The solution folder that <see cref="ScenarioRepository.AllProjectsSolution"/> holds the sproj in, such as <c>/src/</c>.</summary>
   public string SolutionFolder { get; }

   /// <summary>The sproj's project file, from the repository's root.</summary>
   public string ProjectFile => $"{Folder}/{Name}.csproj";

   /// <summary>The sproj's code file, from the repository's root.</summary>
   public string CodeFile => $"{Folder}/{Name}.cs";

   /// <summary>The project file that <see cref="AddNCrunchProject"/> adds, from the repository's root.</summary>
   public string NCrunchProjectFile => $"{Folder}/{Name}.v3.ncrunchproject";

   /// <summary>References <paramref name="sproj"/>, and calls its code.</summary>
   public void References(ScenarioSproj sproj)
   {
      ReferencesWithoutUsing(sproj);
      _sprojsWhoseCodeItUses.Add(sproj);
      WriteCode();
   }

   /// <summary>References <paramref name="sproj"/>, and calls none of its code: the reference could go, and the sproj would still build.</summary>
   public void ReferencesWithoutUsing(ScenarioSproj sproj) => AddItem(new XElement("ProjectReference", new XAttribute("Include", PathTo(sproj))));

   /// <summary>References <paramref name="sproj"/>, which grants this sproj access to its internals, and calls its internal code.</summary>
   public void UsesTheInternalsOf(ScenarioSproj sproj)
   {
      References(sproj);
      sproj.AddItem(new XElement("InternalsVisibleTo", new XAttribute("Include", Name)));
      _sprojsWhoseInternalsItUses.Add(sproj);
      WriteCode();
   }

   /// <summary>References the package <paramref name="id"/> at <paramref name="version"/>, outside FlexRef's pairs.</summary>
   public void ReferencesPackage(string id, string version) => AddItem(new XElement("PackageReference", new XAttribute("Include", id), new XAttribute("Version", version)));

   /// <summary>
   /// Adds an example to the sproj's <c>_docs</c> folder, <c>_docs/Example.cs</c>, as Compze's published pages have: code that the sproj<br/>
   /// must not compile, as it declares the class the sproj's code does, so that the sproj builds only while it compiles none of it.
   /// </summary>
   public void AddDocsExample() => WriteFile("_docs/Example.cs", $"namespace {Name};", "", "public static class Code {}");

   /// <summary>Adds the sproj's NCrunch project file, <see cref="NCrunchProjectFile"/>, as Compze's sprojs have.</summary>
   public void AddNCrunchProject() => _repository.WriteFile(NCrunchProjectFile, "<ProjectConfiguration>", "  <Settings />", "</ProjectConfiguration>");

   /// <summary>Writes <paramref name="lines"/> to the file at <paramref name="path"/>, a path from the sproj's folder.</summary>
   public void WriteFile(string path, params string[] lines) => _repository.WriteFile($"{Folder}/{path}", lines);

   /// <summary>Adds code of the sproj's in the file at <paramref name="path"/>, a path from its folder: a class of its own, <paramref name="className"/>, in its namespace.</summary>
   public void AddClass(string path, string className) => WriteFile(path, $"namespace {Name};", "", $"public static class {className} {{ public static string Describe() => \"{className}\"; }}");

   string PathTo(ScenarioSproj sproj) => Path.GetRelativePath(Path.Combine(_repository.Root, Folder), Path.Combine(_repository.Root, sproj.ProjectFile)).Replace('/', '\\');

   void WriteCode()
   {
      var calls = _sprojsWhoseCodeItUses.Select(sproj => $"global::{sproj.Name}.Code.Describe()")
                                        .Concat(_sprojsWhoseInternalsItUses.Select(sproj => $"global::{sproj.Name}.Code.DescribeInternally()"));
      _repository.WriteFile(CodeFile,
                            $"namespace {Name};",
                            "",
                            "public static class Code",
                            "{",
                            $"   public static string Describe() => string.Concat(\"{Name}\"{string.Concat(calls.Select(call => $", {call}"))});",
                            $"   internal static string DescribeInternally() => \"{Name}\";",
                            "}");
   }

   void AddItem(XElement item)
   {
      var project = XDocument.Parse(_repository.ReadFile(ProjectFile));
      project.Root!.Add(new XElement("ItemGroup", item));
      var text = new StringBuilder();
      using(var writer = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true, Indent = true, NewLineChars = "\n" })) project.Save(writer);
      _repository.WriteFile(ProjectFile, text.ToString());
   }
}
