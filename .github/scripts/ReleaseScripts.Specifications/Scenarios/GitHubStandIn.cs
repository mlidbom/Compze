using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// Stands in for GitHub for one scenario: for GitHub's API, as gh reads it, with the CI runs the scenario adds. gh sends its requests<br/>
/// of GitHub's API to a local web server, through a Unix domain socket that gh's configuration in <see cref="EnvironmentOfTheScripts"/><br/>
/// names, and git reads every repository on GitHub from a folder that holds no repository, as the <c>url.&lt;base&gt;.insteadOf</c><br/>
/// of <see cref="EnvironmentOfTheScripts"/> specifies. A repository or anything of the API that the scenario didn't add reads as<br/>
/// missing, so a scenario never reaches GitHub.
/// </summary>
/// <remarks>
/// gh's <c>http_unix_socket</c> setting sends its requests over the socket as plain HTTP, whatever the address: so the scripts run the<br/>
/// real gh, with its <c>--jq</c> and <c>--paginate</c>, and the stand-in supplies only GitHub's responses.
/// </remarks>
sealed class GitHubStandIn : IDisposable
{
   const string GitHub = "https://github.com/";

   /// <summary>The naming convention for GitHub API response fields, such as <c>head_sha</c>, <c>workflow_runs</c>.</summary>
   static readonly JsonSerializerOptions AsGitHubsApiSpellsIt = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

   readonly string _folder;
   readonly string _ghConfigurationFolder;
   readonly string _apiSocketPath;
   readonly WebApplication _server;

   /// <summary>The CI runs the scenario added, by their ids, which number them from 1 in the order the scenario added them.</summary>
   readonly ConcurrentDictionary<long, ScenarioCiRun> _ciRuns = new();

   GitHubStandIn(string folder, UnixDomainSocketEndPoint apiSocket)
   {
      _folder = folder;
      _apiSocketPath = apiSocket.ToString();
      Directory.CreateDirectory(folder);
      _ghConfigurationFolder = Path.Combine(folder, "gh-configuration");
      Directory.CreateDirectory(_ghConfigurationFolder);
      File.WriteAllText(Path.Combine(_ghConfigurationFolder, "config.yml"), $"http_unix_socket: {_apiSocketPath.Replace('\\', '/')}\n");

      var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
      builder.Logging.ClearProviders();
      builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(apiSocket));
      _server = builder.Build();
      MapTheCiRunsOfGitHubsApi();
      _server.Start();
   }

   /// <summary>Starts the stand-in, which stores gh's configuration in <paramref name="folder"/>, and responds to gh on <paramref name="apiSocket"/>.</summary>
   public static GitHubStandIn Start(string folder, UnixDomainSocketEndPoint apiSocket) => new(folder, apiSocket);

   /// <summary>Places the socket directly in the temporary folder. <see cref="UnixDomainSocketEndPoint"/> checks the platform's<br/>
   /// socket path limit before the scenario starts its servers.</summary>
   internal static UnixDomainSocketEndPoint NewApiSocketAddress() => new(Path.Combine(Path.GetTempPath(), $"gh-{Path.GetRandomFileName()}.sock"));

   /// <summary>
   /// What the scripts' environment needs for them to read this stand-in where they would read GitHub: git configuration, as environment<br/>
   /// variables, that has git read each GitHub repository from a folder that holds no repository; and gh's configuration, which has it<br/>
   /// send its requests of GitHub's API here, with a token that GitHub would reject.
   /// </summary>
   public IReadOnlyDictionary<string, string> EnvironmentOfTheScripts => new Dictionary<string, string>
                                                                          {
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
   /// Adds a run of the CI workflow of <paramref name="repository"/>, <c>&lt;owner&gt;/&lt;name&gt;</c>, of <paramref name="commit"/>, still<br/>
   /// running, with the next id: started after every run added before it.
   /// </summary>
   public ScenarioCiRun AddCiRun(string repository, string commit)
   {
      var run = new ScenarioCiRun(_ciRuns.Count + 1, repository, commit);
      _ciRuns[run.Id] = run;
      return run;
   }

   public void Dispose()
   {
      ((IDisposable)_server).Dispose();
      File.Delete(_apiSocketPath);
   }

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
}
