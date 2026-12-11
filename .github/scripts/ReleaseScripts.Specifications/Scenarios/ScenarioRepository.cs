using System.Globalization;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// The small throwaway git repository a scenario builds, laid out as Compze's: packages under <c>src</c>, each with its project file,<br/>
/// its version and its changelog, release tags, and a copy of Compze's release scripts and DevScripts, which work on the repository<br/>
/// they are in. What the scenario publishes goes to its own <see cref="PublicFeedsStandIn"/>, which the scripts read as the public<br/>
/// feeds, and what they would read of GitHub, CI runs included, its own <see cref="GitHubStandIn"/>. A scenario may add Compze's other release<br/>
/// repositories (<see cref="AddOtherReleaseRepository"/>), and a repository that uses Compze's packages<br/>
/// (<see cref="AddConsumerRepository"/>). All of it lives in a folder under the temporary folder, which <see cref="Dispose"/> deletes.
/// </summary>
public sealed class ScenarioRepository : ReleaseRepository, IDisposable
{
   /// <summary>The repository Compze's packages name in their manifests.</summary>
   static readonly Uri CompzeUrl = new("https://github.com/mlidbom/Compze.git");

   /// <summary>The repository, as Compze's workflows give it to the scripts, <c>${{ github.repository }}</c>: <c>&lt;owner&gt;/&lt;name&gt;</c>.</summary>
   const string CompzeOnGitHub = "mlidbom/Compze";

   /// <summary>The folder, in the repository, of what the scenarios add to run the scripts: not Compze's, and not committed.</summary>
   const string HarnessFolder = "scenario-harness";

   /// <summary>The acknowledgements of unreleased changes, as in Compze, from the repository's root: each scenario's own, empty to begin with.</summary>
   public const string AcknowledgedUnreleasedChangesFile = ".github/scripts/AcknowledgedUnreleasedChanges.txt";

   /// <summary>
   /// The build-wide file that sets <see cref="SetBuildWideProperty"/>'s properties, which Directory.Build.targets imports, as Compze's<br/>
   /// sets the versions it takes of the packages other repositories release.
   /// </summary>
   const string BuildWidePropertiesFile = "CompzePackagesFromOtherRepositories.props";

   /// <summary>Long enough for the release checks to evaluate the packages' projects with MSBuild, and to build and run the post-release binding check.</summary>
   static readonly TimeSpan ScriptTimeout = TimeSpan.FromMinutes(5);

   static readonly string FilesFromCompze = Path.Combine(AppContext.BaseDirectory, "ScenarioRepositoryFiles");

   /// <summary>The scenario's folder, which holds this repository, <see cref="ScenarioGitRepository.Root"/>, and everything else of the scenario's.</summary>
   readonly string _scenarioFolder;
   readonly DateTime _createdAt;

   /// <summary>The temporary folder of the scripts the scenario runs, which holds what they keep there, such as their clones of Compze's other release repositories.</summary>
   readonly string _temporaryFolder;

   readonly GitHubStandIn _gitHub;
   readonly SortedDictionary<string, string> _buildWideProperties = new(StringComparer.Ordinal);

   public ScenarioRepository() : this(Path.Combine(Path.GetTempPath(), $"release-scripts-scenario-{Guid.NewGuid():N}"), PublicFeedsStandIn.Start()) {}

   ScenarioRepository(string scenarioFolder, PublicFeedsStandIn publicFeeds)
      : base(Path.Combine(scenarioFolder, "Compze"), CompzeUrl, publicFeeds, Path.Combine(scenarioFolder, "Temp"),
             "/.github/scripts/*", $"!/{AcknowledgedUnreleasedChangesFile}", "/DevScripts/", "/nupkgs/", "/release/", $"/{HarnessFolder}/")
   {
      _scenarioFolder = scenarioFolder;
      _createdAt = DateTime.Now;
      _temporaryFolder = Path.Combine(scenarioFolder, "Temp");
      Directory.CreateDirectory(_temporaryFolder);
      // A Unix domain socket's path may hold 107 characters at most: so the socket is in the scenario's folder itself.
      _gitHub = GitHubStandIn.Start(Path.Combine(scenarioFolder, "GitHub"), apiSocket: Path.Combine(scenarioFolder, "gh.sock"));
      CopyIn(FilesFromCompze, "");
      CopyIn(Path.Combine(AppContext.BaseDirectory, "ScenarioHarness"), HarnessFolder);

      WriteFile("Directory.Build.props", "<Project>", "</Project>");
      // As Compze's: the build-wide properties, such as the versions it takes of the packages other repositories release.
      WriteFile("Directory.Build.targets", "<Project>", $"""  <Import Project="{BuildWidePropertiesFile}" />""", "</Project>");
      WriteBuildWideProperties();
      WriteFile(AcknowledgedUnreleasedChangesFile, "# Acknowledged unreleased changes: one line per package, <PackageId> <full commit id> <reason>.");
      // As Compze's, which records the packages it retired: none, to begin with.
      WriteFile("RetiredNuGetPackageIds.txt", "# Package identities Compze no longer publishes under, one line per retired id: <retired package id> -> <what replaced it>");
      // The binding check's project takes its Compze.Contracts version from Compze's build files, which the repository's own don't have.
      WriteFile(".github/scripts/PostReleaseBindingCheck/Directory.Build.props", "<Project>", """  <Import Project="CompzePackagesFromOtherRepositories.props" />""", "</Project>");
      Commit("The repository");
   }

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

   /// <summary>
   /// Releases the packages at the commit checked out, as Create Releases does: publishes each at its version, then tags the version,<br/>
   /// <c>&lt;PackageId&gt;/v&lt;Version&gt;</c>.
   /// </summary>
   public void Release(params ScenarioPackage[] packages)
   {
      Publish(packages);
      foreach(var package in packages) TagTheRelease(package);
   }

   /// <summary>Tags the package's version, <c>&lt;PackageId&gt;/v&lt;Version&gt;</c>, at the commit checked out, and publishes nothing.</summary>
   public void TagTheRelease(ScenarioPackage package)
   {
      AssertIsCommitted(package);
      Git("tag", package.ReleaseTag);
   }

   /// <summary>
   /// Adds the repository of another of Compze's release repositories, <c>https://github.com/mlidbom/&lt;<paramref name="name"/>&gt;</c>,<br/>
   /// such as Compze.Utilities, as the scenario's <see cref="GitHubStandIn"/> serves it.
   /// </summary>
   public OtherReleaseRepository AddOtherReleaseRepository(string name) => new(name, PublicFeeds, _gitHub, _temporaryFolder);

   /// <summary>Adds a repository that uses Compze's packages, as Deskmancer does, which restores them from the scenario's public feeds.</summary>
   public ConsumerRepository AddConsumerRepository() => new(Path.Combine(_scenarioFolder, "Consumer"), PublicFeeds.NuGetOrgServiceIndex, Path.Combine(Root, "global.json"));

   /// <summary>Adds a run of Compze's CI workflow of the commit checked out, still running, as GitHub lists it: started after every CI run added before it.</summary>
   public ScenarioCiRun AddCiRun() => _gitHub.AddCiRun(CompzeUrl, HeadCommit());

   /// <summary>
   /// Starts a CI run of the commit checked out, after every CI run added before it, and runs its first jobs as <c>ci.yml</c> runs them for<br/>
   /// a push: <c>Find-EarlierCiRunCoveringCommit.ps1</c>, then, when it names a run to wait for, <c>Wait-ForTheCiRunItReliesOn.ps1</c>, which<br/>
   /// reads that run every <paramref name="timeBetweenReads"/>, for at most <paramref name="longestWait"/>.
   /// </summary>
   public CiRunsFirstJobs RunTheFirstJobsOfACiRun(TimeSpan timeBetweenReads, TimeSpan longestWait)
   {
      var commit = HeadCommit();
      var thisRun = AddCiRun();
      var outputsFile = Path.Combine(_temporaryFolder, $"outputs-of-the-look-{Guid.NewGuid():N}");
      var look = RunPowerShell(["-File", ".github/scripts/Find-EarlierCiRunCoveringCommit.ps1", "-Repository", CompzeOnGitHub, "-CommitSha", commit, "-RunId", $"{thisRun.Id}"],
                               new Dictionary<string, string> { ["GITHUB_OUTPUT"] = outputsFile })
                .Succeeded("Find-EarlierCiRunCoveringCommit.ps1");
      var outputs = File.ReadAllLines(outputsFile).Select(line => line.Split('=', 2)).ToDictionary(output => output[0], output => output[1], StringComparer.Ordinal);
      long? runToWaitFor = outputs["run-to-wait-for"] is { Length: > 0 } id ? long.Parse(id, CultureInfo.InvariantCulture) : null;
      var wait = runToWaitFor is null
                    ? null
                    : RunPowerShell(["-File", ".github/scripts/Wait-ForTheCiRunItReliesOn.ps1", "-Repository", CompzeOnGitHub, "-RunId", $"{runToWaitFor}",
                                     "-TimeBetweenReads", timeBetweenReads.ToString("c", CultureInfo.InvariantCulture), "-LongestWait", longestWait.ToString("c", CultureInfo.InvariantCulture)]);
      return new CiRunsFirstJobs(commit, new ScriptRun(look), skipsItsTestJobs: outputs["found"] == "true", runToWaitFor, wait is null ? null : new ScriptRun(wait));
   }

   /// <inheritdoc cref="PublicFeedsStandIn.AnswerTheNextReadOfEachFeedWithAServerError"/>
   public void AnswerTheNextReadOfEachPublicFeedWithAServerError() => PublicFeeds.AnswerTheNextReadOfEachFeedWithAServerError();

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
   /// PowerShell, but with the stand-ins of <c>DevScriptsStandIns.ps1</c>: it neither asks GitHub whether a release is still<br/>
   /// publishing nor builds, as <c>C-Pack</c> packs as <c>Pack-ScenarioPackages.ps1</c> does.
   /// </summary>
   public ScriptRun RunDevScriptsCommand(string commandLine) => new(RunDevScriptsCommandLine(commandLine));

   /// <summary>
   /// Runs <c>C-Get-CompzeUpgradeReport</c> in <paramref name="consumer"/>, as a person runs it there with this repository's DevScripts,<br/>
   /// as <see cref="RunDevScriptsCommand"/> runs a command. What the report's restore downloads goes to a NuGet global packages folder<br/>
   /// of the scenario's own, so that the scenario's packages never reach this machine's.
   /// </summary>
   public UpgradeReportRun RunUpgradeReport(ConsumerRepository consumer) =>
      new(new ScriptRun(RunDevScriptsCommandLine($"Set-Location -LiteralPath '{consumer.Root}'; C-Get-CompzeUpgradeReport",
                                                 new Dictionary<string, string> { ["NUGET_PACKAGES"] = Path.Combine(_scenarioFolder, "NuGetPackages") })));

   ProgramRun RunDevScriptsCommandLine(string commandLine, IReadOnlyDictionary<string, string>? environment = null) =>
      RunPowerShell(["-File", Path.Combine(HarnessFolder, "Invoke-DevScriptsCommand.ps1"), "-CommandLine", commandLine, "-StandIns", Path.Combine(HarnessFolder, "DevScriptsStandIns.ps1")], environment);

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

   public void Dispose()
   {
      PublicFeeds.Dispose();
      _gitHub.Dispose();
      // Git writes its objects read-only, which Windows doesn't delete.
      foreach(var file in Directory.EnumerateFiles(_scenarioFolder, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
      try { Directory.Delete(_scenarioFolder, recursive: true); }
      catch(IOException exception)
      {
         ScriptScenarios.Probe.Write($"the scenario's folder wasn't deleted: {exception.Message}");
         foreach(var process in System.Diagnostics.Process.GetProcesses())
         {
            try { if(process.StartTime >= _createdAt.AddSeconds(-1)) ScriptScenarios.Probe.Write($"  alive, started {process.StartTime:HH:mm:ss.fff}: {process.ProcessName} {process.Id}"); }
            catch(Exception) {}
         }
         ScriptScenarios.Probe.Write($"  left in Temp: {string.Join(", ", Directory.Exists(_temporaryFolder) ? Directory.EnumerateFileSystemEntries(_temporaryFolder).Select(Path.GetFileName) : ["(gone)"])}");
         var commandLines = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("pwsh", ["-NoProfile", "-NonInteractive", "-Command",
            $"Get-CimInstance Win32_Process | Where-Object {{ $_.CreationDate -ge [datetime]'{_createdAt.AddSeconds(-1):o}' }} | ForEach-Object {{ \"  $($_.ProcessId) parent $($_.ParentProcessId) started $($_.CreationDate.ToString('HH:mm:ss.fff')): $($_.CommandLine)\" }}"])
            { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
         var held = System.Diagnostics.Stopwatch.StartNew();
         while(held.Elapsed < TimeSpan.FromSeconds(30))
         {
            Thread.Sleep(50);
            try
            {
               Directory.Delete(_scenarioFolder, recursive: true);
               ScriptScenarios.Probe.Write($"  deleted {held.ElapsedMilliseconds} ms after the first try");
               break;
            }
            catch(IOException) {}
         }
         ScriptScenarios.Probe.Write($"  processes started since the scenario, by Get-CimInstance:{Environment.NewLine}{commandLines.StandardOutput.ReadToEnd()}");
         throw;
      }
   }

   /// <summary>
   /// Runs PowerShell in the repository with the scenario's stand-ins in place of the public feeds and GitHub, and with the scenario's<br/>
   /// temporary folder as its own.
   /// </summary>
   ProgramRun RunPowerShell(IEnumerable<string> arguments, IReadOnlyDictionary<string, string>? environment = null) =>
      ProgramRun.Of("pwsh", ["-NoProfile", "-NonInteractive", ..arguments], Root, ScriptTimeout,
                    new Dictionary<string, string>
                    {
                       [PublicFeedsStandIn.EnvironmentVariable] = PublicFeeds.Address,
                       ["TEMP"] = _temporaryFolder,
                       ["TMP"] = _temporaryFolder,
                       ["TMPDIR"] = _temporaryFolder
                    }.Concat(_gitHub.EnvironmentOfTheScripts)
                     .Concat(environment ?? new Dictionary<string, string>())
                     .ToDictionary());
}
