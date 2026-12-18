using System.Globalization;
using System.Net.Sockets;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// The small throwaway git repository a scenario builds, laid out as Compze's: Compze's one version, packages under <c>src</c>, each<br/>
/// with its project file and its changelog, release tags, and a copy of Compze's release scripts and DevScripts, which work on the<br/>
/// repository they are in. Its main branch is checked out, and its remote <c>origin</c> has the main branch it last released. What the<br/>
/// scripts would read of GitHub's API comes from the scenario's own <see cref="GitHubStandIn"/>. A scenario may add a repository that<br/>
/// uses Compze's packages (<see cref="AddConsumerRepository"/>). <see cref="Dispose"/> cleans up the scenario's folder and the socket<br/>
/// through which gh reaches <see cref="GitHubStandIn"/>.
/// </summary>
public sealed class ScenarioRepository : ReleaseRepository, IDisposable
{
   /// <summary>The repository, as Compze's workflows give it to the scripts, <c>${{ github.repository }}</c>: <c>&lt;owner&gt;/&lt;name&gt;</c>.</summary>
   const string CompzeOnGitHub = "mlidbom/Compze";

   /// <summary>The folder, in the repository, of what the scenarios add to run the scripts: not Compze's, and not committed.</summary>
   const string HarnessFolder = "scenario-harness";

   /// <summary>Long enough for <c>C-Find-ConsumersTheReleaseMayBreak</c> to build the packages at two commits.</summary>
   static readonly TimeSpan ScriptTimeout = TimeSpan.FromMinutes(5);

   static readonly string FilesFromCompze = Path.Combine(AppContext.BaseDirectory, "ScenarioRepositoryFiles");

   /// <summary>The folder holding this repository, <see cref="ScenarioGitRepository.Root"/>, and the scenario's other files.</summary>
   readonly string _scenarioFolder;

   /// <summary>The temporary folder of the scripts the scenario runs, which holds what they keep there.</summary>
   readonly string _temporaryFolder;

   readonly GitHubStandIn _gitHub;

   public ScenarioRepository() : this(Path.Combine(Path.GetTempPath(), $"release-scripts-scenario-{Guid.NewGuid():N}"),
                                      GitHubStandIn.NewApiSocketAddress()) {}

   ScenarioRepository(string scenarioFolder, UnixDomainSocketEndPoint gitHubSocket)
      : base(Path.Combine(scenarioFolder, "Compze"),
             "/.github/scripts/*", "/DevScripts/", "/nupkgs/", "/release/", $"/{HarnessFolder}/")
   {
      _scenarioFolder = scenarioFolder;
      _temporaryFolder = Path.Combine(scenarioFolder, "Temp");
      Directory.CreateDirectory(_temporaryFolder);
      _gitHub = GitHubStandIn.Start(Path.Combine(scenarioFolder, "GitHub"), gitHubSocket);
      CopyIn(FilesFromCompze, "");
      CopyIn(Path.Combine(AppContext.BaseDirectory, "ScenarioHarness"), HarnessFolder);

      WriteFile("Directory.Build.props", "<Project>", "</Project>");
      WriteFile("Directory.Build.targets", "<Project>", "</Project>");
      // As Compze's: every project under src has Compze's one version.
      WriteFile("src/Directory.Build.props", "<Project>", $"""  <Import Project="..\{CompzeVersionFile}" />""", "</Project>");
      SetVersion("1.0.0");
      Commit("The repository");
      var origin = Path.Combine(scenarioFolder, "origin.git");
      ProgramRun.Of("git", ["init", "--quiet", "--bare", "--initial-branch=main", origin], scenarioFolder, TimeSpan.FromMinutes(1)).Succeeded("git init --bare");
      Git("remote", "add", "origin", origin);
      Git("push", "--quiet", "origin", "main");
   }

   /// <summary>
   /// Releases the packages at the commit checked out, as a merge to main and Create Releases do: pushes it to <c>origin</c>'s main, and<br/>
   /// tags each package's version, <c>&lt;PackageId&gt;/v&lt;Version&gt;</c>, as Create Releases does once the shared feed serves them.
   /// </summary>
   public void Release(params ScenarioPackage[] packages)
   {
      foreach(var package in packages) AssertIsCommitted(package);
      Git("push", "--quiet", "origin", "HEAD:main");
      foreach(var package in packages) Git("tag", package.ReleaseTag);
   }

   /// <summary>Releases every package at Compze's one version, <see cref="ReleaseRepository.Version"/>, as <see cref="Release"/> does.</summary>
   public void ReleaseTheVersion() => Release([..Packages.Where(package => !package.HasAVersionOfItsOwn)]);

   /// <summary>Main gains a commit on <c>origin</c> that the commit checked out lacks, as when another branch merges meanwhile.</summary>
   public void MainGainsACommitThisCheckoutLacks()
   {
      Git("commit", "--quiet", "--allow-empty", "--message", "Another branch's change");
      Git("push", "--quiet", "origin", "HEAD:main");
      Git("reset", "--quiet", "--hard", "HEAD~1");
   }

   /// <summary>Adds a repository that uses Compze's packages, as Deskmancer does.</summary>
   public ConsumerRepository AddConsumerRepository() => new(Path.Combine(_scenarioFolder, "Consumer"));

   /// <summary>Adds a run of Compze's CI workflow of the commit checked out, still running, as GitHub lists it: started after every CI run added before it.</summary>
   public ScenarioCiRun AddCiRun() => _gitHub.AddCiRun(CompzeOnGitHub, HeadCommit());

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

   /// <summary>
   /// Packs every package and runs the release checks, as Create Releases' pack job does: <c>C-Pack -CI</c>, then<br/>
   /// <c>Invoke-ReleaseChecks.ps1 -StageDirectory release -Verbose</c>.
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
   public ScriptRun RunDevScriptsCommand(string commandLine) =>
      new(RunPowerShell(["-File", Path.Combine(HarnessFolder, "Invoke-DevScriptsCommand.ps1"), "-CommandLine", commandLine, "-StandIns", Path.Combine(HarnessFolder, "DevScriptsStandIns.ps1")]));

   /// <summary>Prepares the release with <c>C-Prepare-Release</c>, as <see cref="RunDevScriptsCommand"/> runs it, and leaves its changes uncommitted.</summary>
   public void PrepareTheRelease() => RunDevScriptsCommandThatMustSucceed("C-Prepare-Release");

   void RunDevScriptsCommandThatMustSucceed(string commandLine)
   {
      var run = RunDevScriptsCommand(commandLine);
      if(run.ExitCode != 0) throw new InvalidOperationException($"{commandLine} failed:{Environment.NewLine}{run.PrintedText}");
   }

   public void Dispose()
   {
      _gitHub.Dispose();
      // Git writes its objects read-only, which Windows doesn't delete.
      foreach(var file in Directory.EnumerateFiles(_scenarioFolder, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
      Directory.Delete(_scenarioFolder, recursive: true);
   }

   /// <summary>
   /// Runs PowerShell in the repository with the scenario's stand-in in place of GitHub, and with the scenario's temporary folder as<br/>
   /// its own.
   /// </summary>
   ProgramRun RunPowerShell(IEnumerable<string> arguments, IReadOnlyDictionary<string, string>? environment = null) =>
      ProgramRun.Of("pwsh", ["-NoProfile", "-NonInteractive", ..arguments], Root, ScriptTimeout,
                    new Dictionary<string, string>
                    {
                       ["TEMP"] = _temporaryFolder,
                       ["TMP"] = _temporaryFolder,
                       ["TMPDIR"] = _temporaryFolder
                    }.Concat(_gitHub.EnvironmentOfTheScripts)
                     .Concat(environment ?? new Dictionary<string, string>())
                     .ToDictionary());
}
