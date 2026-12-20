using ScriptScenarios;

namespace DevScripts.Specifications.Scenarios;

/// <summary>
/// The small throwaway git repository a scenario builds, laid out as Compze's: its sprojs under <c>src</c> and <c>test</c>, each in a<br/>
/// folder named as it is, the solutions at its root, <see cref="AllProjectsSolution"/> holding every sproj, FlexRef's configuration,<br/>
/// and a copy of DevScripts, whose commands work on the repository they are in. Its files have LF line endings, as Compze's checkouts<br/>
/// have. It restores no package from any feed: its NuGet.config names none. All of it lives in a folder under the temporary folder,<br/>
/// which <see cref="Dispose"/> deletes.
/// </summary>
public sealed class ScenarioRepository : ScenarioGitRepository, IDisposable
{
   /// <summary>The solution that holds every sproj, as Compze's does, which DevScripts' commands work from.</summary>
   public const string AllProjectsSolution = "Compze.AllProjects.slnx";

   /// <summary>The environment variable that preserves each scenario's folder after it has run when it is <c>true</c>: see <see cref="Dispose"/>.</summary>
   public const string KeepTheScenariosVariable = "DEVSCRIPTS_SPECIFICATIONS_KEEP_THE_SCENARIOS";

   /// <summary>The folder, in the repository, of what the scenarios add to run DevScripts' commands: not Compze's, and not committed.</summary>
   const string HarnessFolder = "scenario-harness";

   /// <summary>Long enough for a command that cleans, syncs FlexRef and evaluates the sprojs with MSBuild, and for a build of the solution.</summary>
   static readonly TimeSpan ProgramTimeout = TimeSpan.FromMinutes(3);

   /// <summary>The scenario's folder, which holds this repository, <see cref="ScenarioGitRepository.Root"/>, and everything else of the scenario's.</summary>
   readonly string _scenarioFolder;

   /// <summary>The temporary folder of the programs the scenario runs.</summary>
   readonly string _temporaryFolder;

   readonly List<ScenarioSproj> _sprojs = [];

   public ScenarioRepository() : this(Path.Combine(Path.GetTempPath(), $"devscripts-scenario-{Guid.NewGuid():N}")) {}

   ScenarioRepository(string scenarioFolder) : base(Path.Combine(scenarioFolder, "Compze"), "/DevScripts/", $"/{HarnessFolder}/", "bin/", "obj/")
   {
      _scenarioFolder = scenarioFolder;
      _temporaryFolder = Path.Combine(scenarioFolder, "Temp");
      Directory.CreateDirectory(_temporaryFolder);
      CopyIn(Path.Combine(AppContext.BaseDirectory, "ScenarioRepositoryFiles"), "");
      CopyIn(Path.Combine(AppContext.BaseDirectory, "ScenarioHarness"), HarnessFolder);

      // No package source, so that nothing a scenario builds restores anything from a feed: <clear/> leaves out the sources and their
      // mapping that a NuGet.config of the user's names.
      WriteFile("NuGet.config",
                "<configuration>",
                "  <packageSources>",
                "    <clear />",
                "  </packageSources>",
                "  <packageSourceMapping>",
                "    <clear />",
                "  </packageSourceMapping>",
                "</configuration>");
      WriteFile("FlexRef.config.xml", "<FlexRef>", "  <AutoDiscover />", "</FlexRef>");
      // As Compze's: a library is packable unless its project file says otherwise, which makes it a package FlexRef's sync finds.
      WriteFile("src/Directory.Build.props",
                "<Project>",
                """  <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)..'))" />""",
                "  <PropertyGroup>",
                "    <TargetFramework>net11.0</TargetFramework>",
                "  </PropertyGroup>",
                "</Project>");
      // As Compze's, whose test projects Microsoft.NET.Test.Sdk makes unpackable.
      WriteFile("test/Directory.Build.props",
                "<Project>",
                "  <PropertyGroup>",
                "    <IsPackable>false</IsPackable>",
                "  </PropertyGroup>",
                """  <Import Project="$(MSBuildThisFileDirectory)../src/Directory.Build.props" />""",
                "</Project>");
      WriteAllProjectsSolution();
      Commit("The repository");
   }

   protected override string NewLine => "\n";

   /// <summary>Commits a symlink with its target left as plain text in the checkout, as git does with <c>core.symlinks=false</c>.</summary>
   public void CommitSymlinkCheckedOutAsPlainText(string path, string target)
   {
      WriteFile(path, target);
      var blob = Git("hash-object", "-w", path).Output.Single();
      Git("update-index", "--add", "--cacheinfo", $"120000,{blob},{path}");
      Git("commit", "--quiet", "--message", "The shared rules symlink");
   }

   /// <summary>Adds a library, a packable sproj, at <c>src/&lt;<paramref name="name"/>&gt;</c>, which <see cref="AllProjectsSolution"/> holds in <paramref name="solutionFolder"/>.</summary>
   public ScenarioSproj AddLibrary(string name, string solutionFolder = "/src/") => Add(new ScenarioSproj(this, name, "src", solutionFolder));

   /// <summary>Adds a specifications sproj, one that is no package, at <c>test/&lt;<paramref name="name"/>&gt;</c>, which <see cref="AllProjectsSolution"/> holds in <paramref name="solutionFolder"/>.</summary>
   public ScenarioSproj AddSpecifications(string name, string solutionFolder = "/test/") => Add(new ScenarioSproj(this, name, "test", solutionFolder));

   ScenarioSproj Add(ScenarioSproj sproj)
   {
      _sprojs.Add(sproj);
      WriteAllProjectsSolution();
      return sproj;
   }

   /// <summary>Adds a solution of only some of the sprojs, <paramref name="fileName"/> at the repository's root, as Compze has beside <see cref="AllProjectsSolution"/>.</summary>
   public void AddSolution(string fileName, params ScenarioSproj[] sprojs) =>
      WriteFile(fileName, ["<Solution>", ..sprojs.Select(sproj => $"""  <Project Path="{sproj.ProjectFile}" />"""), "</Solution>"]);

   void WriteAllProjectsSolution() =>
      WriteFile(AllProjectsSolution,
                ["<Solution>",
                 .._sprojs.GroupBy(sproj => sproj.SolutionFolder)
                          .SelectMany(folder => (string[])[$"""  <Folder Name="{folder.Key}">""",
                                                           ..folder.Select(sproj => $"""    <Project Path="{sproj.ProjectFile}" />"""),
                                                           "  </Folder>"]),
                 "</Solution>"]);

   /// <summary>Syncs FlexRef, as <c>C-FlexRef-Sync</c> does: the flex references, <c>Directory.Build.props</c> and the NCrunch solutions.</summary>
   public void SyncFlexRef() => RunDevScriptsCommandThatMustSucceed("C-FlexRef-Sync | Out-Null");

   /// <summary>
   /// Gives <see cref="RepositorySnapshot.ProjectFilesSolutionsAndDirectoryBuildProps"/> CRLF line endings, as a checkout made with<br/>
   /// <c>core.autocrlf</c> has them. Nothing to commit: <c>.gitattributes</c> enforces LF for text files in Git, as Compze's does.
   /// </summary>
   public void GiveCrlfLineEndingsToTheProjectFilesSolutionsAndDirectoryBuildProps()
   {
      foreach(var file in Snapshot().ProjectFilesSolutionsAndDirectoryBuildProps.Select(path => Path.Combine(Root, path)))
         File.WriteAllText(file, File.ReadAllText(file).ReplaceLineEndings("\r\n"));
   }

   /// <summary>
   /// Runs a command of the repository's copy of DevScripts, such as <c>C-Rename-Project -Old Compze.Library -New Compze.Renamed</c>,<br/>
   /// as a person runs it in PowerShell. A script in the scenario harness can supply <paramref name="standIns"/> for external commands.
   /// </summary>
   public ScriptRun RunDevScriptsCommand(string commandLine, string? standIns = null) =>
      new(RunPowerShell(["-File", Path.Combine(HarnessFolder, "Invoke-DevScriptsCommand.ps1"), "-CommandLine", commandLine,
                         ..standIns is null ? Array.Empty<string>() : ["-StandIns", Path.Combine(HarnessFolder, standIns)]]));

   void RunDevScriptsCommandThatMustSucceed(string commandLine)
   {
      var run = RunDevScriptsCommand(commandLine);
      if(run.ExitCode != 0) throw new InvalidOperationException($"{commandLine} failed:{Environment.NewLine}{run.PrintedText}");
   }

   /// <summary>Builds <see cref="AllProjectsSolution"/>, as <c>dotnet build</c> does, printing only its warnings and errors.</summary>
   public ProgramRun BuildTheSolution() => RunProgram("dotnet", ["build", AllProjectsSolution, "-verbosity:quiet", "-nologo"]);

   /// <summary>
   /// What the repository holds now: each file of its own, line endings and all, and each folder. Left out are git's folder, the copy<br/>
   /// of DevScripts, the scenario harness and build output.
   /// </summary>
   public RepositorySnapshot Snapshot() => new(Root, ["/.git/", "/DevScripts/", $"/{HarnessFolder}/", "/bin/", "/obj/"]);

   ProgramRun RunPowerShell(IEnumerable<string> arguments) => RunProgram("pwsh", ["-NoProfile", "-NonInteractive", ..arguments]);

   /// <summary>Runs <paramref name="program"/> in the repository, with the scenario's temporary folder as its own.</summary>
   ProgramRun RunProgram(string program, IEnumerable<string> arguments) =>
      ProgramRun.Of(program, arguments, Root, ProgramTimeout,
                    new Dictionary<string, string> { ["TEMP"] = _temporaryFolder, ["TMP"] = _temporaryFolder, ["TMPDIR"] = _temporaryFolder });

   /// <summary>
   /// Deletes the scenario's folder, unless the environment variable <see cref="KeepTheScenariosVariable"/> is <c>true</c>: then it stays,<br/>
   /// <c>devscripts-scenario-&lt;guid&gt;</c> in the temporary folder, for a person to look into what a scenario did.
   /// </summary>
   public void Dispose()
   {
      if(Environment.GetEnvironmentVariable(KeepTheScenariosVariable) == "true") return;
      // Git writes its objects read-only, which Windows doesn't delete.
      foreach(var file in Directory.EnumerateFiles(_scenarioFolder, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
      Directory.Delete(_scenarioFolder, recursive: true);
   }
}
