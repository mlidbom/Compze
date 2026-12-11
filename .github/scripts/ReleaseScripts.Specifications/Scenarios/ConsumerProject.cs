using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>A project of a <see cref="ConsumerRepository"/>, an SDK-style C# project with no code, whose references the scenario sets.</summary>
public sealed class ConsumerProject
{
   readonly ConsumerRepository _repository;

   internal ConsumerProject(ConsumerRepository repository, string path)
   {
      _repository = repository;
      Path = path;
      _repository.WriteFile(path,
                            """<Project Sdk="Microsoft.NET.Sdk">""",
                            "  <PropertyGroup>",
                            "    <TargetFramework>net11.0</TargetFramework>",
                            "  </PropertyGroup>",
                            "</Project>");
   }

   /// <summary>The project file, from the repository's root, with forward slashes, such as <c>App/App.csproj</c>.</summary>
   public string Path { get; }

   /// <summary>References the package <paramref name="id"/> at <paramref name="version"/>.</summary>
   public void ReferencePackage(string id, string version) => AddItem(new XElement("PackageReference", new XAttribute("Include", id), new XAttribute("Version", version)));

   /// <summary>References the package <paramref name="id"/> at the version a <c>Directory.Packages.props</c> names, under central package management.</summary>
   public void ReferencePackage(string id) => AddItem(new XElement("PackageReference", new XAttribute("Include", id)));

   void AddItem(XElement item)
   {
      var project = XDocument.Parse(_repository.ReadFile(Path));
      project.Root!.Add(new XElement("ItemGroup", item));
      var text = new StringBuilder();
      using(var writer = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true, Indent = true, NewLineChars = Environment.NewLine })) project.Save(writer);
      _repository.WriteFile(Path, text.ToString());
   }
}
