using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// Stands in for GitHub for one scenario: for Compze's other release repositories, such as Compze.Utilities, and for the assets of<br/>
/// their releases. Git reads a repository at <c>https://github.com/&lt;owner&gt;/&lt;name&gt;.git</c> from <see cref="RepositoryFolder"/>,<br/>
/// as the <c>url.&lt;base&gt;.insteadOf</c> of <see cref="EnvironmentOfTheScripts"/> tells it to, and a local web server serves the<br/>
/// assets the scenario attaches to their releases where the scripts read GitHub's release downloads when<br/>
/// <see cref="EnvironmentVariable"/> names it. A repository or an asset the scenario didn't add reads as missing, so a scenario never<br/>
/// reaches GitHub.
/// </summary>
sealed class GitHubStandIn : IDisposable
{
   /// <summary>The environment variable that tells the scripts the address of the server standing in for GitHub's release downloads.</summary>
   const string EnvironmentVariable = "COMPZE_GITHUB_STAND_IN";

   const string GitHub = "https://github.com/";

   readonly string _folder;
   readonly WebApplication _server;
   readonly string _address;

   /// <summary>
   /// Each asset's content, by the repository's path on GitHub, <c>&lt;owner&gt;/&lt;name&gt;</c>, whatever its case, as GitHub takes it, then by<br/>
   /// <c>&lt;release tag&gt;/&lt;asset&gt;</c>.
   /// </summary>
   readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte[]>> _releaseAssets = new(StringComparer.OrdinalIgnoreCase);

   GitHubStandIn(string folder)
   {
      _folder = folder;
      Directory.CreateDirectory(folder);
      var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
      builder.Logging.ClearProviders();
      builder.WebHost.UseUrls("http://127.0.0.1:0");
      _server = builder.Build();
      // As GitHub serves a release's assets: as bytes, whatever they hold. A release tag may hold slashes, as Compze.Threading/v1.0.0 does.
      _server.MapGet("/{owner}/{name}/releases/download/{**tagAndAsset}", (string owner, string name, string tagAndAsset) =>
                        _releaseAssets.TryGetValue($"{owner}/{name}", out var assets) && assets.TryGetValue(tagAndAsset, out var content)
                           ? Results.Bytes(content, "application/octet-stream")
                           : Results.NotFound());
      _server.Start();
      _address = _server.Urls.Single() + "/";
   }

   /// <summary>Starts the stand-in, which keeps the repositories it serves in <paramref name="folder"/>.</summary>
   public static GitHubStandIn Start(string folder) => new(folder);

   /// <summary>
   /// What the scripts' environment needs for them to read this stand-in where they would read GitHub: <see cref="EnvironmentVariable"/>,<br/>
   /// and git configuration, as environment variables, that has git read each GitHub repository from <see cref="RepositoryFolder"/>.
   /// </summary>
   public IReadOnlyDictionary<string, string> EnvironmentOfTheScripts => new Dictionary<string, string>
                                                                          {
                                                                             [EnvironmentVariable] = _address,
                                                                             ["GIT_CONFIG_COUNT"] = "1",
                                                                             ["GIT_CONFIG_KEY_0"] = $"url.{_folder.Replace('\\', '/')}/.insteadOf",
                                                                             ["GIT_CONFIG_VALUE_0"] = GitHub
                                                                          };

   /// <summary>
   /// Where git reads the repository at <paramref name="repositoryUrl"/>, such as <c>https://github.com/mlidbom/Compze.Utilities</c>:<br/>
   /// the folder the url names for git, with <c>.git</c>, which a scenario makes a git repository of.
   /// </summary>
   public string RepositoryFolder(Uri repositoryUrl) => Path.Combine(_folder, $"{RepositoryPath(repositoryUrl)}.git");

   /// <summary>Attaches <paramref name="content"/> to the release <paramref name="tag"/> of the repository at <paramref name="repositoryUrl"/>, as its asset <paramref name="asset"/>.</summary>
   public void AttachToTheRelease(Uri repositoryUrl, string tag, string asset, byte[] content) =>
      _releaseAssets.GetOrAdd(RepositoryPath(repositoryUrl), _ => new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal))[$"{tag}/{asset}"] = content;

   public void Dispose() => ((IDisposable)_server).Dispose();

   /// <summary>The repository's path on GitHub, <c>&lt;owner&gt;/&lt;name&gt;</c>, without the <c>.git</c> git's url of it has.</summary>
   static string RepositoryPath(Uri repositoryUrl)
   {
      if(!string.Equals(repositoryUrl.Host, "github.com", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException($"{repositoryUrl} is no repository on GitHub.", nameof(repositoryUrl));
      var path = repositoryUrl.AbsolutePath.Trim('/');
      return path.EndsWith(".git", StringComparison.Ordinal) ? path[..^".git".Length] : path;
   }
}
