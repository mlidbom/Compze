using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A repository that uses Compze's packages, as Deskmancer and JAStudio do, where a scenario runs <c>C-Get-CompzeUpgradeReport</c>. A git<br/>
/// repository with a solution, <c>Consumer.slnx</c>, of the projects <see cref="AddProject"/> adds, and a NuGet.config whose one package<br/>
/// source is the scenario's nuget.org (<see cref="PublicFeedsStandIn"/>).
/// </summary>
public sealed class ConsumerRepository : ScenarioGitRepository
{
   const string SolutionFile = "Consumer.slnx";

   readonly List<ConsumerProject> _projectsInTheSolution = [];

   internal ConsumerRepository(string root, string nuGetOrgServiceIndex, string globalJson) : base(root)
   {
      // Its one source, and none of this machine's: <clear/> leaves out the sources and their mapping that a NuGet.config of the user's names.
      WriteFile("NuGet.config",
                "<configuration>",
                "  <packageSources>",
                "    <clear />",
                $"""    <add key="nuget.org" value="{nuGetOrgServiceIndex}" allowInsecureConnections="true" />""",
                "  </packageSources>",
                "  <packageSourceMapping>",
                "    <clear />",
                "  </packageSourceMapping>",
                "</configuration>");
      WriteFile(".gitignore", "bin/", "obj/");
      File.Copy(globalJson, Path.Combine(Root, "global.json"));
      WriteSolution();
      Commit("The repository");
   }

   /// <summary>Adds a project at <paramref name="path"/>, such as <c>App/App.csproj</c>, to the repository and to its solution.</summary>
   public ConsumerProject AddProject(string path)
   {
      var project = new ConsumerProject(this, path);
      _projectsInTheSolution.Add(project);
      WriteSolution();
      return project;
   }

   /// <summary>Adds a project at <paramref name="path"/> to the repository, and not to its solution, as a script's or a tool's may be.</summary>
   public ConsumerProject AddProjectOutsideTheSolution(string path) => new(this, path);

   /// <summary>
   /// Writes <c>Directory.Packages.props</c> in <paramref name="folder"/>, a path from the repository's root, empty for the root: central<br/>
   /// package management, for the projects in the folder and below it, with transitive pinning or without it, naming each of<br/>
   /// <paramref name="versions"/>, a package id and its version, in a <c>PackageVersion</c> line.
   /// </summary>
   public void WritePackagesProps(string folder, bool withTransitivePinning, params (string PackageId, string Version)[] versions) =>
      WriteFile(Path.Combine(folder, "Directory.Packages.props"),
                [
                   "<Project>",
                   "  <PropertyGroup>",
                   "    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>",
                   $"    <CentralPackageTransitivePinningEnabled>{(withTransitivePinning ? "true" : "false")}</CentralPackageTransitivePinningEnabled>",
                   "  </PropertyGroup>",
                   "  <ItemGroup>",
                   ..versions.Select(version => $"""    <PackageVersion Include="{version.PackageId}" Version="{version.Version}" />"""),
                   "  </ItemGroup>",
                   "</Project>"
                ]);

   /// <summary>Has git ignore <paramref name="pattern"/>, as a line of the repository's <c>.gitignore</c>.</summary>
   public void Ignore(string pattern) => File.AppendAllLines(Path.Combine(Root, ".gitignore"), [pattern]);

   /// <summary>Adds a worktree of the repository in <paramref name="folder"/>, a path from its root, on a new branch, <paramref name="branch"/>, from the commit checked out.</summary>
   public void AddWorktree(string folder, string branch) => Git("worktree", "add", "--quiet", "-b", branch, Path.Combine(Root, folder));

   void WriteSolution() =>
      WriteFile(SolutionFile, ["<Solution>", .._projectsInTheSolution.Select(project => $"""  <Project Path="{project.Path}" />"""), "</Solution>"]);
}
