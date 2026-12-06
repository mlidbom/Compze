namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// The small throwaway git repository a scenario builds, laid out as Compze's: packages under <c>src</c>, each with its project file,<br/>
/// its version and its changelog, release tags, and a copy of Compze's release scripts and DevScripts, which work on the repository<br/>
/// they are in. What the scenario publishes goes to its own <see cref="PublicFeedsStandIn"/>, which the scripts read as the public<br/>
/// feeds. Lives in a folder under the temporary folder, which <see cref="Dispose"/> deletes.
/// </summary>
public sealed class ScenarioRepository : IDisposable
{
   /// <summary>The folder, in the repository, of what the scenarios add to run the scripts: not Compze's, and not committed.</summary>
   const string HarnessFolder = "scenario-harness";

   /// <summary>The acknowledgements of unreleased changes, as in Compze, from the repository's root: each scenario's own, empty to begin with.</summary>
   public const string AcknowledgedUnreleasedChangesFile = ".github/scripts/AcknowledgedUnreleasedChanges.txt";

   /// <summary>
   /// The build-wide file that sets <see cref="SetBuildWideProperty"/>'s properties, which Directory.Build.targets imports, as Compze's<br/>
   /// sets the versions it takes of the packages other repositories release.
   /// </summary>
   const string BuildWidePropertiesFile = "CompzePackagesFromOtherRepositories.props";

   static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(1);

   /// <summary>Long enough for the release checks to evaluate the packages' projects with MSBuild, and to build and run the post-release binding check.</summary>
   static readonly TimeSpan ScriptTimeout = TimeSpan.FromMinutes(5);

   static readonly string FilesFromCompze = Path.Combine(AppContext.BaseDirectory, "ScenarioRepositoryFiles");

   readonly PublicFeedsStandIn _publicFeeds = PublicFeedsStandIn.Start();
   readonly Dictionary<string, ScenarioPackage> _packages = [];
   readonly SortedDictionary<string, string> _buildWideProperties = new(StringComparer.Ordinal);

   public ScenarioRepository()
   {
      Root = Path.Combine(Path.GetTempPath(), $"release-scripts-scenario-{Guid.NewGuid():N}");
      CopyFolder(FilesFromCompze, Root);
      CopyFolder(Path.Combine(AppContext.BaseDirectory, "ScenarioHarness"), Path.Combine(Root, HarnessFolder));

      WriteFile("Directory.Build.props", "<Project>", "</Project>");
      // As Compze's: the build-wide properties, such as the versions it takes of the packages other repositories release.
      WriteFile("Directory.Build.targets", "<Project>", $"""  <Import Project="{BuildWidePropertiesFile}" />""", "</Project>");
      WriteBuildWideProperties();
      WriteFile(AcknowledgedUnreleasedChangesFile, "# Acknowledged unreleased changes: one line per package, <PackageId> <full commit id> <reason>.");
      // The binding check's project takes its Compze.Contracts version from Compze's build files, which the repository's own don't have.
      WriteFile(".github/scripts/PostReleaseBindingCheck/Directory.Build.props", "<Project>", """  <Import Project="CompzePackagesFromOtherRepositories.props" />""", "</Project>");

      Git("init", "--quiet", "--initial-branch=main");
      foreach(var (name, value) in new[]
                                   {
                                      ("user.name", "A release scripts scenario"), ("user.email", "scenario@example.invalid"),
                                      ("commit.gpgsign", "false"), ("tag.gpgsign", "false"),
                                      ("core.hooksPath", ".git/no-hooks")
                                   })
         Git("config", name, value);
      File.WriteAllLines(Path.Combine(Root, ".git", "info", "exclude"),
                         ["/.github/scripts/*", $"!/{AcknowledgedUnreleasedChangesFile}", "/DevScripts/", "/nupkgs/", "/release/", $"/{HarnessFolder}/"]);
      Commit("The repository");
   }

   /// <summary>The repository's root folder.</summary>
   public string Root { get; }

   /// <summary>
   /// Sets an MSBuild property for every project, in the build-wide file that Directory.Build.targets imports: such as<br/>
   /// <c>CompzeDbPoolVersion</c>, which a project's <c>PackageReference</c> takes its version from, <c>$(CompzeDbPoolVersion)</c>.
   /// </summary>
   public void SetBuildWideProperty(string name, string value)
   {
      _buildWideProperties[name] = value;
      WriteBuildWideProperties();
   }

   void WriteBuildWideProperties() =>
      WriteFile(BuildWidePropertiesFile, ["<Project>", "  <PropertyGroup>", .._buildWideProperties.Select(property => $"    <{property.Key}>{property.Value}</{property.Key}>"), "  </PropertyGroup>", "</Project>"]);

   /// <summary>The packages under <c>src</c>.</summary>
   public IReadOnlyCollection<ScenarioPackage> Packages => _packages.Values;

   /// <summary>Adds a package under <c>src</c>, at <paramref name="version"/>, with a changelog whose one section is that version's.</summary>
   public ScenarioPackage AddPackage(string id, string version = "1.0.0")
   {
      var package = new ScenarioPackage(this, id, version);
      _packages.Add(id, package);
      return package;
   }

   /// <summary>Commits every change in the repository.</summary>
   public void Commit(string message)
   {
      Git("add", "--all");
      Git("commit", "--quiet", "--message", message);
   }

   /// <summary>
   /// Releases the packages at the commit checked out, as Create Releases does: publishes each at its version, then tags the version,<br/>
   /// <c>&lt;PackageId&gt;/v&lt;Version&gt;</c>.
   /// </summary>
   public void Release(params ScenarioPackage[] packages)
   {
      Publish(packages);
      foreach(var package in packages) TagTheRelease(package);
   }

   /// <summary>Publishes each package at its version, packed from the commit checked out, to the public feeds, and tags nothing.</summary>
   public void Publish(params ScenarioPackage[] packages)
   {
      foreach(var package in packages) AssertIsCommitted(package);
      var packed = Path.Combine(Root, HarnessFolder, $"packed-{Guid.NewGuid():N}");
      RunPowerShell(["-File", Path.Combine(HarnessFolder, "Pack-ScenarioPackages.ps1"), "-RepositoryRoot", Root, "-OutputDirectory", packed, "-PackageId", string.Join(',', packages.Select(package => package.Id))])
        .Succeeded($"Packing {string.Join(", ", packages.Select(package => package.Id))}");
      foreach(var package in packages) _publicFeeds.Publish(package.Id, package.Version, File.ReadAllBytes(Path.Combine(packed, $"{package.Id}.{package.Version}.nupkg")));
      Directory.Delete(packed, recursive: true);
   }

   /// <summary>Tags the package's version, <c>&lt;PackageId&gt;/v&lt;Version&gt;</c>, at the commit checked out, and publishes nothing.</summary>
   public void TagTheRelease(ScenarioPackage package)
   {
      AssertIsCommitted(package);
      Git("tag", package.ReleaseTag);
   }

   /// <summary>A release is of what is committed: a scenario that releases a package it hasn't committed is a scenario's mistake.</summary>
   void AssertIsCommitted(ScenarioPackage package)
   {
      if(Git("status", "--porcelain", "--", package.ProjectFolder).Output.Count > 0)
         throw new InvalidOperationException($"The scenario releases {package.Id} with changes it hasn't committed. Commit them first.");
   }

   /// <summary>Removes the package's folder: the package leaves the repository, as Compze's DbPool and Threading did.</summary>
   public void Remove(ScenarioPackage package)
   {
      Directory.Delete(Path.Combine(Root, package.ProjectFolder), recursive: true);
      _packages.Remove(package.Id);
   }

   /// <summary>
   /// Packs every package and runs the release checks, as Create Releases' pack job does: <c>C-Pack -CI</c>, then<br/>
   /// <c>Invoke-ReleaseChecks.ps1 -StageDirectory release -Verbose -NoSummary</c>.
   /// </summary>
   public ReleaseChecksRun RunReleaseChecks()
   {
      var run = RunPowerShell(["-File", Path.Combine(HarnessFolder, "Invoke-ReleaseChecksAsCreateReleasesDoes.ps1")]);
      return new ReleaseChecksRun(new ScriptRun(run), HeadCommit(), Path.Combine(Root, "release", "release.json"));
   }

   /// <summary>
   /// Runs a command of the repository's copy of DevScripts, such as <c>C-Prepare-Release -Patch</c>, as a person runs it in<br/>
   /// PowerShell, but that it neither asks GitHub whether a release is still publishing nor builds: <c>C-Pack</c> packs as<br/>
   /// <c>Pack-ScenarioPackages.ps1</c> does.
   /// </summary>
   public ScriptRun RunDevScriptsCommand(string commandLine) =>
      new(RunPowerShell(["-File", Path.Combine(HarnessFolder, "Invoke-DevScriptsCommand.ps1"), "-CommandLine", commandLine]));

   /// <summary>Acknowledges the package's changes since its release up to the commit checked out, with <c>C-Acknowledge-UnreleasedChanges</c>.</summary>
   public void AcknowledgeUnreleasedChanges(ScenarioPackage package, string reason) =>
      RunDevScriptsCommandThatMustSucceed($"C-Acknowledge-UnreleasedChanges {package.Id} -Reason '{reason}'");

   /// <summary>Prepares the release with <c>C-Prepare-Release</c>, as <see cref="RunDevScriptsCommand"/> runs it, and leaves its changes uncommitted.</summary>
   public void PrepareTheRelease() => RunDevScriptsCommandThatMustSucceed("C-Prepare-Release");

   void RunDevScriptsCommandThatMustSucceed(string commandLine)
   {
      var run = RunDevScriptsCommand(commandLine);
      if(run.ExitCode != 0) throw new InvalidOperationException($"{commandLine} failed:{Environment.NewLine}{run.PrintedText}");
   }

   /// <summary>The full id of the commit checked out.</summary>
   public string HeadCommit() => Git("rev-parse", "HEAD").Output.Single();

   /// <summary>The files that differ from the commit checked out, as <c>git status --porcelain</c> lists them.</summary>
   public IReadOnlyList<string> ChangedFiles() => Git("status", "--porcelain").Output;

   /// <summary>Writes <paramref name="lines"/> to the file at <paramref name="path"/>, a path from the repository's root.</summary>
   public void WriteFile(string path, params string[] lines)
   {
      var file = Path.Combine(Root, path);
      Directory.CreateDirectory(Path.GetDirectoryName(file)!);
      File.WriteAllText(file, string.Join(Environment.NewLine, lines) + Environment.NewLine);
   }

   /// <summary>The text of the file at <paramref name="path"/>, a path from the repository's root, with its lines ending in <c>\n</c>.</summary>
   public string ReadFile(string path) => File.ReadAllText(Path.Combine(Root, path)).ReplaceLineEndings("\n");

   public void Dispose()
   {
      _publicFeeds.Dispose();
      // Git writes its objects read-only, which Windows doesn't delete.
      foreach(var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
      Directory.Delete(Root, recursive: true);
   }

   ProgramRun Git(params string[] arguments) => ProgramRun.Of("git", arguments, Root, GitTimeout).Succeeded($"git {string.Join(' ', arguments)}");

   ProgramRun RunPowerShell(IEnumerable<string> arguments) =>
      ProgramRun.Of("pwsh", ["-NoProfile", "-NonInteractive", ..arguments], Root, ScriptTimeout,
                    new Dictionary<string, string> { [PublicFeedsStandIn.EnvironmentVariable] = _publicFeeds.Address });

   static void CopyFolder(string source, string destination)
   {
      foreach(var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
      {
         var copy = Path.Combine(destination, Path.GetRelativePath(source, file));
         Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
         File.Copy(file, copy);
      }
   }
}
