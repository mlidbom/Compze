using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// Stands in for GitHub for one scenario: for Compze's other release repositories, such as Compze.Utilities, for the assets of their<br/>
/// releases, and for GitHub's API, as gh reads it, with the CI runs the scenario adds. Git reads a repository at<br/>
/// <c>https://github.com/&lt;owner&gt;/&lt;name&gt;.git</c> from <see cref="RepositoryFolder"/>, as the <c>url.&lt;base&gt;.insteadOf</c> of<br/>
/// <see cref="EnvironmentOfTheScripts"/> tells it to; a local web server serves the assets the scenario attaches to their releases where<br/>
/// the scripts read GitHub's release downloads when <see cref="EnvironmentVariable"/> names it; and gh sends its requests of GitHub's API<br/>
/// to the same server, through a Unix domain socket that gh's configuration in <see cref="EnvironmentOfTheScripts"/> names. A repository,<br/>
/// an asset or anything of the API that the scenario didn't add reads as missing, so a scenario never reaches GitHub.
/// </summary>
/// <remarks>
/// gh's <c>http_unix_socket</c> setting sends its requests over the socket as plain HTTP, whatever the address: so the scripts run the<br/>
/// real gh, with its <c>--jq</c> and <c>--paginate</c>, and only GitHub's answers are stood in for.
/// </remarks>
sealed class GitHubStandIn : IDisposable
{
   /// <summary>The environment variable that tells the scripts the address of the server standing in for GitHub's release downloads.</summary>
   const string EnvironmentVariable = "COMPZE_GITHUB_STAND_IN";

   const string GitHub = "https://github.com/";

   /// <summary>How GitHub's API spells the names of what it answers with: <c>head_sha</c>, <c>workflow_runs</c>.</summary>
   static readonly JsonSerializerOptions AsGitHubsApiSpellsIt = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

   readonly string _folder;
   readonly string _ghConfigurationFolder;
   readonly WebApplication _server;
   readonly string _address;

   /// <summary>
   /// Each asset's content, by the repository's path on GitHub, <c>&lt;owner&gt;/&lt;name&gt;</c>, whatever its case, as GitHub takes it, then by<br/>
   /// <c>&lt;release tag&gt;/&lt;asset&gt;</c>.
   /// </summary>
   readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte[]>> _releaseAssets = new(StringComparer.OrdinalIgnoreCase);

   /// <summary>The CI runs the scenario added, by their ids, which number them from 1 in the order the scenario added them.</summary>
   readonly ConcurrentDictionary<long, ScenarioCiRun> _ciRuns = new();

   GitHubStandIn(string folder, string apiSocket)
   {
      _folder = folder;
      Directory.CreateDirectory(folder);
      _ghConfigurationFolder = Path.Combine(folder, "gh-configuration");
      Directory.CreateDirectory(_ghConfigurationFolder);
      File.WriteAllText(Path.Combine(_ghConfigurationFolder, "config.yml"), $"http_unix_socket: {apiSocket.Replace('\\', '/')}\n");

      var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
      builder.Logging.ClearProviders();
      builder.WebHost.ConfigureKestrel(kestrel =>
      {
         kestrel.Listen(IPAddress.Loopback, 0);
         kestrel.ListenUnixSocket(apiSocket);
      });
      _server = builder.Build();
      _server.Use(async (context, next) =>
      {
         var path = context.Request.Path + context.Request.QueryString;
         ScriptScenarios.Probe.Write($"GitHubStandIn request entered: {path}");
         var took = System.Diagnostics.Stopwatch.StartNew();
         await next(context);
         ScriptScenarios.Probe.Write($"GitHubStandIn request answered after {took.ElapsedMilliseconds} ms: {path}");
      });
      // As GitHub serves a release's assets: as bytes, whatever they hold. A release tag may hold slashes, as Compze.Threading/v1.0.0 does.
      _server.MapGet("/{owner}/{name}/releases/download/{**tagAndAsset}", (string owner, string name, string tagAndAsset) =>
                        _releaseAssets.TryGetValue($"{owner}/{name}", out var assets) && assets.TryGetValue(tagAndAsset, out var content)
                           ? Results.Bytes(content, "application/octet-stream")
                           : Results.NotFound());
      MapTheCiRunsOfGitHubsApi();
      _server.Start();
      _address = _server.Urls.Single(url => url.StartsWith("http://127.0.0.1:", StringComparison.Ordinal)) + "/";
   }

   /// <summary>Starts the stand-in, which keeps the repositories it serves in <paramref name="folder"/>, and answers gh on <paramref name="apiSocket"/>.</summary>
   public static GitHubStandIn Start(string folder, string apiSocket) => new(folder, apiSocket);

   /// <summary>
   /// What the scripts' environment needs for them to read this stand-in where they would read GitHub: <see cref="EnvironmentVariable"/>;<br/>
   /// git configuration, as environment variables, that has git read each GitHub repository from <see cref="RepositoryFolder"/>; and gh's<br/>
   /// configuration, which has it send its requests of GitHub's API here, with a token that GitHub would refuse.
   /// </summary>
   public IReadOnlyDictionary<string, string> EnvironmentOfTheScripts => new Dictionary<string, string>
                                                                          {
                                                                             [EnvironmentVariable] = _address,
                                                                             ["GIT_CONFIG_COUNT"] = "1",
                                                                             ["GIT_CONFIG_KEY_0"] = $"url.{_folder.Replace('\\', '/')}/.insteadOf",
                                                                             ["GIT_CONFIG_VALUE_0"] = GitHub,
                                                                             ["GH_CONFIG_DIR"] = _ghConfigurationFolder,
                                                                             ["GH_HOST"] = "github.com",
                                                                             ["GH_TOKEN"] = "a-scenario-token",
                                                                             ["GH_NO_UPDATE_NOTIFIER"] = "1",
                                                                             ["GH_PROMPT_DISABLED"] = "1"
                                                                          };

   /// <summary>
   /// Where git reads the repository at <paramref name="repositoryUrl"/>, such as <c>https://github.com/mlidbom/Compze.Utilities</c>:<br/>
   /// the folder the url names for git, with <c>.git</c>, which a scenario makes a git repository of.
   /// </summary>
   public string RepositoryFolder(Uri repositoryUrl) => Path.Combine(_folder, $"{RepositoryPath(repositoryUrl)}.git");

   /// <summary>Attaches <paramref name="content"/> to the release <paramref name="tag"/> of the repository at <paramref name="repositoryUrl"/>, as its asset <paramref name="asset"/>.</summary>
   public void AttachToTheRelease(Uri repositoryUrl, string tag, string asset, byte[] content) =>
      _releaseAssets.GetOrAdd(RepositoryPath(repositoryUrl), _ => new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal))[$"{tag}/{asset}"] = content;

   /// <summary>
   /// Adds a run of the CI workflow of the repository at <paramref name="repositoryUrl"/>, of <paramref name="commit"/>, still running,<br/>
   /// with the next id: started after every run added before it.
   /// </summary>
   public ScenarioCiRun AddCiRun(Uri repositoryUrl, string commit)
   {
      var run = new ScenarioCiRun(_ciRuns.Count + 1, RepositoryPath(repositoryUrl), commit);
      _ciRuns[run.Id] = run;
      return run;
   }

   public void Dispose() => ((IDisposable)_server).Dispose();

   /// <summary>What the scripts read of the CI runs in GitHub's API: the runs of a commit, a run, and a run's jobs.</summary>
   void MapTheCiRunsOfGitHubsApi()
   {
      _server.MapGet("/repos/{owner}/{name}/actions/workflows/ci.yml/runs", (string owner, string name, HttpRequest request) =>
      {
         object[] runs = [.._ciRuns.Values.Where(run => run.IsOf($"{owner}/{name}") && run.Commit == request.Query["head_sha"]).OrderByDescending(run => run.Id).Select(run => run.AsListed())];
         return Results.Json(new { TotalCount = runs.Length, WorkflowRuns = runs }, AsGitHubsApiSpellsIt);
      });
      _server.MapGet("/repos/{owner}/{name}/actions/runs/{id:long}", (string owner, string name, long id) =>
                        RunOf(owner, name, id) is {} run ? Results.Json(run.ReadAlone(), AsGitHubsApiSpellsIt) : Results.NotFound());
      _server.MapGet("/repos/{owner}/{name}/actions/runs/{id:long}/jobs", (string owner, string name, long id) =>
                        RunOf(owner, name, id) is {} run ? Results.Json(run.Jobs(), AsGitHubsApiSpellsIt) : Results.NotFound());
   }

   ScenarioCiRun? RunOf(string owner, string name, long id) => _ciRuns.TryGetValue(id, out var run) && run.IsOf($"{owner}/{name}") ? run : null;

   /// <summary>The repository's path on GitHub, <c>&lt;owner&gt;/&lt;name&gt;</c>, without the <c>.git</c> git's url of it has.</summary>
   static string RepositoryPath(Uri repositoryUrl)
   {
      if(!string.Equals(repositoryUrl.Host, "github.com", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException($"{repositoryUrl} is no repository on GitHub.", nameof(repositoryUrl));
      var path = repositoryUrl.AbsolutePath.Trim('/');
      return path.EndsWith(".git", StringComparison.Ordinal) ? path[..^".git".Length] : path;
   }
}
