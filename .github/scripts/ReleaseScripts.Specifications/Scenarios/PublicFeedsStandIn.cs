using System.Collections.Concurrent;
using System.IO.Compression;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A local web server that stands in for the public feeds, nuget.org and the shared feed, for one scenario: it serves what the<br/>
/// scenario published, as the feeds' package content APIs lay it out, at the paths the release scripts' <c>lib/PublicFeeds.ps1</c><br/>
/// reads when <see cref="EnvironmentVariable"/> names its <see cref="Address"/>. What a scenario publishes is on nuget.org, and the<br/>
/// shared feed is empty, as it is once nuget.org serves every release. A restore reads its nuget.org at <see cref="NuGetOrgServiceIndex"/>.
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
      _server.Use(async (context, next) =>
      {
         var path = context.Request.Path + context.Request.QueryString;
         ScriptScenarios.Probe.Write($"PublicFeedsStandIn request entered: {path}");
         var took = System.Diagnostics.Stopwatch.StartNew();
         await next(context);
         ScriptScenarios.Probe.Write($"PublicFeedsStandIn request answered after {took.ElapsedMilliseconds} ms: {path}");
      });
      _server.Use((context, next) =>
      {
         if(!_feedsWhoseNextReadFails.TryRemove(FeedPathOf(context.Request.Path), out _)) return next(context);
         context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
         return Task.CompletedTask;
      });
      // A restore needs only the package content API, which NuGet's service index calls the package base address.
      _server.MapGet("/nuget.org/v3/index.json", (HttpRequest request) =>
                        Results.Json(new Dictionary<string, object>
                                     {
                                        ["version"] = "3.0.0",
                                        ["resources"] = new[] { new Dictionary<string, string> { ["@id"] = $"{request.Scheme}://{request.Host}/nuget.org/v3-flatcontainer/", ["@type"] = "PackageBaseAddress/3.0.0" } }
                                     }));
      _server.MapGet("/nuget.org/v3-flatcontainer/{id}/index.json", (string id) =>
                        _nupkgs.TryGetValue(id, out var versions)
                           ? Results.Json(new { versions = versions.Keys.OrderBy(it => it, StringComparer.Ordinal).ToArray() })
                           : Results.NotFound());
      _server.MapGet("/nuget.org/v3-flatcontainer/{id}/{version}/{file}", (string id, string version, string file) =>
                        _nupkgs.TryGetValue(id, out var versions) && versions.TryGetValue(version, out var nupkg)
                           ? file.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase) ? Results.Bytes(ManifestIn(nupkg), "application/xml") : Results.Bytes(nupkg, "application/octet-stream")
                           : Results.NotFound());
      _server.MapGet("/shared-feed/sleet.packageindex.json", () => Results.Json(new { packages = new Dictionary<string, string[]>() }));
      _server.Start();
      Address = _server.Urls.Single() + "/";
   }

   /// <summary>The server's address, such as <c>http://127.0.0.1:50123/</c>.</summary>
   public string Address { get; }

   /// <summary>The service index of its nuget.org, which a NuGet.config names as a package source.</summary>
   public string NuGetOrgServiceIndex => $"{Address}nuget.org/v3/index.json";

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
