using Compze.Threading.ResourceAccess;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A run of Compze's CI workflow, <c>ci.yml</c>, of the full matrix, that a scenario adds to its <see cref="GitHubStandIn"/>, which<br/>
/// returns the same data as GitHub's API, including its commit, its status, its conclusion once it has completed, and its jobs. It<br/>
/// is still running until the scenario completes it, with <see cref="Complete"/> or <see cref="CompleteAfterItsFirstReadWhileRunning"/>.
/// </summary>
public sealed class ScenarioCiRun
{
   /// <summary>The first job of every CI run, which chooses its test jobs.</summary>
   const string FirstJob = "Choose the test jobs";

   /// <summary>The job of a CI run that waits for the run it relies on, when that run is still running.</summary>
   const string WaitJob = "Wait for the CI run it relies on";

   /// <summary>The names of the test jobs of a full run: the full matrix's, as Compze's CI scripts declare it, read once for every scenario.</summary>
   static readonly Lazy<IReadOnlyList<string>> TestJobsOfAFullRun = new(ReadTheTestJobsOfAFullRun);

   readonly IThreadShared<Progress> _progress = IThreadShared.New(new Progress());
   readonly string _repository;

   internal ScenarioCiRun(long id, string repository, string commit)
   {
      Id = id;
      _repository = repository;
      Commit = commit;
   }

   /// <summary>The run's id, which GitHub numbers its runs by: of two runs, the one started earlier has the lower id.</summary>
   public long Id { get; }

   /// <summary>The full id of the commit the run tests.</summary>
   public string Commit { get; }

   /// <summary>Whether the run is of <paramref name="repository"/>, given as <c>&lt;owner&gt;/&lt;name&gt;</c>, whatever its case, as GitHub takes it.</summary>
   internal bool IsOf(string repository) => string.Equals(_repository, repository, StringComparison.OrdinalIgnoreCase);

   /// <summary>Completes the run with <paramref name="conclusion"/>.</summary>
   public void Complete(CiRunConclusion conclusion) => _progress.Locked(it => it.Conclusion = conclusion);

   /// <summary>
   /// Completes the run with <paramref name="conclusion"/> right after the first read of the run alone, <c>actions/runs/&lt;id&gt;</c>,<br/>
   /// that finds it still running: as a run does that ends while another run waits for it, reading it again and again.
   /// </summary>
   public void CompleteAfterItsFirstReadWhileRunning(CiRunConclusion conclusion) => _progress.Locked(it => it.ConclusionAfterItsFirstReadWhileRunning = conclusion);

   /// <summary>The run as GitHub's API lists it among a workflow's runs.</summary>
   internal object AsListed() => _progress.Locked(AsGitHubStatesIt);

   /// <summary>The run as GitHub's API returns it for an individual request, after which it completes when the scenario said it would.</summary>
   internal object ReadAlone() => _progress.Locked(progress =>
   {
      var answer = AsGitHubStatesIt(progress);
      if(progress.Conclusion is null && progress.ConclusionAfterItsFirstReadWhileRunning is {} conclusion) progress.Conclusion = conclusion;
      return answer;
   });

   /// <summary>
   /// The run's jobs, as GitHub's API lists them: its first job, which has succeeded; the wait for the run it relies on, which a run that<br/>
   /// tests skips, and which GitHub lists all the same; and the test jobs of the full matrix. While the run runs, they run; a run that<br/>
   /// failed has its first test job failed and the others succeeded; a cancelled run's were cancelled.
   /// </summary>
   internal object Jobs() => _progress.Locked(progress =>
   {
      object[] jobs = [Job(FirstJob, CiRunConclusion.Success), new { Name = WaitJob, Status = "completed", Conclusion = "skipped" },
                       ..TestJobsOfAFullRun.Value.Select((name, index) => Job(name, ConclusionOfTestJob(index)))];
      return new { TotalCount = jobs.Length, Jobs = jobs };

      CiRunConclusion? ConclusionOfTestJob(int index) => progress.Conclusion switch
      {
         CiRunConclusion.Failure when index > 0 => CiRunConclusion.Success,
         var conclusion => conclusion
      };
   });

   object AsGitHubStatesIt(Progress progress) => new
                                                 {
                                                    Id,
                                                    Name = "CI",
                                                    HeadBranch = "main",
                                                    HeadSha = Commit,
                                                    DisplayTitle = "A commit",
                                                    Event = "push",
                                                    Status = StatusOf(progress.Conclusion),
                                                    Conclusion = TextOf(progress.Conclusion),
                                                    HtmlUrl = $"https://github.com/{_repository}/actions/runs/{Id}"
                                                 };

   static object Job(string name, CiRunConclusion? conclusion) => new { Name = name, Status = StatusOf(conclusion), Conclusion = TextOf(conclusion) };

   static string StatusOf(CiRunConclusion? conclusion) => conclusion is null ? "in_progress" : "completed";

   static string? TextOf(CiRunConclusion? conclusion) => conclusion switch
   {
      null => null,
      CiRunConclusion.Success => "success",
      CiRunConclusion.Failure => "failure",
      CiRunConclusion.Cancelled => "cancelled",
      _ => throw new ArgumentOutOfRangeException(nameof(conclusion), conclusion, null)
   };

   static IReadOnlyList<string> ReadTheTestJobsOfAFullRun() =>
      ProgramRun.Of("pwsh", ["-NoProfile", "-NonInteractive", "-Command", ". ./lib/CiTestJobs.ps1; GetTheNamesOfTheFullCiMatrix"],
                    Path.Combine(AppContext.BaseDirectory, "ScenarioRepositoryFiles", ".github", "scripts"), TimeSpan.FromMinutes(1))
                .Succeeded("Reading the test jobs of a full CI run from lib/CiTestJobs.ps1")
                .Output;

   /// <summary>How far the run has come: its conclusion once it has completed, and the one it completes with after its first read while running.</summary>
   sealed class Progress
   {
      public CiRunConclusion? Conclusion { get; set; }
      public CiRunConclusion? ConclusionAfterItsFirstReadWhileRunning { get; set; }
   }
}
