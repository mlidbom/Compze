using System.Collections.Concurrent;
using System.IO.Compression;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A local web server that stands in for the public feeds, nuget.org and the shared feed, for one scenario: it serves the versions and<br/>
/// the manifests of what the scenario published, as the feeds' package content APIs lay them out, at the paths the release scripts'<br/>
/// <c>lib/PublicFeeds.ps1</c> reads when <see cref="EnvironmentVariable"/> names its <see cref="Address"/>. What a scenario publishes is<br/>
/// on nuget.org, and the shared feed is empty.
/// </summary>
sealed class PublicFeedsStandIn : IDisposable
{
   /// <summary>The environment variable that tells the release scripts the address of the server standing in for the public feeds.</summary>
   public const string EnvironmentVariable = "COMPZE_PUBLIC_FEEDS_STAND_IN";

   readonly WebApplication _server;

   /// <summary>The nupkg of each published version, by package id, then by version, each whatever its case, as NuGet's are.</summary>
   readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte[]>> _nupkgs = new(StringComparer.OrdinalIgnoreCase);

   /// <summary>Each feed whose next read the stand-in answers with HTTP 503, by the path it serves the feed at, such as <c>/nuget.org/</c>.</summary>
   readonly ConcurrentDictionary<string, byte> _feedsWhoseNextReadFails = new(StringComparer.Ordinal);

   const string NuGetOrgPath = "/nuget.org/";
   const string SharedFeedPath = "/shared-feed/";

   PublicFeedsStandIn()
   {
      var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
      builder.Logging.ClearProviders();
      builder.WebHost.UseUrls("http://127.0.0.1:0");
      _server = builder.Build();
      _server.Use((context, next) =>
      {
         if(!_feedsWhoseNextReadFails.TryRemove(FeedPathOf(context.Request.Path), out _)) return next(context);
         context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
         return Task.CompletedTask;
      });
      _server.MapGet("/nuget.org/v3-flatcontainer/{id}/index.json", (string id) =>
                        _nupkgs.TryGetValue(id, out var versions)
                           ? Results.Json(new { versions = versions.Keys.OrderBy(it => it, StringComparer.Ordinal).ToArray() })
                           : Results.NotFound());
      _server.MapGet("/nuget.org/v3-flatcontainer/{id}/{version}/{file}", (string id, string version, string file) =>
                        file.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase) && _nupkgs.TryGetValue(id, out var versions) && versions.TryGetValue(version, out var nupkg)
                           ? Results.Bytes(ManifestIn(nupkg), "application/xml")
                           : Results.NotFound());
      _server.MapGet("/shared-feed/sleet.packageindex.json", () => Results.Json(new { packages = new Dictionary<string, string[]>() }));
      _server.Start();
      Address = _server.Urls.Single() + "/";
   }

   /// <summary>The server's address, such as <c>http://127.0.0.1:50123/</c>.</summary>
   public string Address { get; }

   public static PublicFeedsStandIn Start() => new();

   /// <summary>Publishes version <paramref name="version"/> of package <paramref name="id"/>, the <paramref name="nupkg"/>, to nuget.org.</summary>
   public void Publish(string id, string version, byte[] nupkg) =>
      _nupkgs.GetOrAdd(id, _ => new ConcurrentDictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase))[version] = nupkg;

   /// <summary>
   /// Has nuget.org and the shared feed each answer their next read with HTTP 503 Service Unavailable, as the shared feed answered a read of<br/>
   /// C-SimulateRelease's on 2026-12-11, and answer as before after it.
   /// </summary>
   public void AnswerTheNextReadOfEachFeedWithAServerError()
   {
      _feedsWhoseNextReadFails[NuGetOrgPath] = 0;
      _feedsWhoseNextReadFails[SharedFeedPath] = 0;
   }

   public void Dispose() => ((IDisposable)_server).Dispose();

   /// <summary>The path of the feed a request reads, of the two the stand-in serves.</summary>
   static string FeedPathOf(PathString requestPath) => requestPath.Value!.StartsWith(SharedFeedPath, StringComparison.Ordinal) ? SharedFeedPath : NuGetOrgPath;

   static byte[] ManifestIn(byte[] nupkg)
   {
      using var archive = new ZipArchive(new MemoryStream(nupkg), ZipArchiveMode.Read);
      using var manifest = archive.Entries.Single(entry => !entry.FullName.Contains('/', StringComparison.Ordinal) && entry.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase)).Open();
      using var bytes = new MemoryStream();
      manifest.CopyTo(bytes);
      return bytes.ToArray();
   }
}
