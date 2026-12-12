using System.Collections.Concurrent;
using System.IO.Compression;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A local web server that stands in for the shared feed, for one scenario: it serves what the scenario published, under<br/>
/// <c>/shared-feed/</c>, as the shared feed lays it out for NuGet's package content API and in Sleet's package index. The release scripts'<br/>
/// <c>lib/SharedFeed.ps1</c> reads it when <see cref="EnvironmentVariable"/> names its <see cref="Address"/>, and a restore reads it at<br/>
/// <see cref="ServiceIndex"/>.
/// </summary>
sealed class SharedFeedStandIn : IDisposable
{
   /// <summary>The environment variable that tells the release scripts the address of the server standing in for the shared feed.</summary>
   public const string EnvironmentVariable = "COMPZE_SHARED_FEED_STAND_IN";

   readonly WebApplication _server;

   /// <summary>The nupkg of each published version, by package id, then by version, each whatever its case, as NuGet's are.</summary>
   readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte[]>> _nupkgs = new(StringComparer.OrdinalIgnoreCase);

   /// <summary>Whether the stand-in answers its next read with HTTP 503.</summary>
   int _answersTheNextReadWithAServerError;

   SharedFeedStandIn()
   {
      var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
      builder.Logging.ClearProviders();
      builder.WebHost.UseUrls("http://127.0.0.1:0");
      _server = builder.Build();
      _server.Use((context, next) =>
      {
         if(Interlocked.Exchange(ref _answersTheNextReadWithAServerError, 0) == 0) return next(context);
         context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
         return Task.CompletedTask;
      });
      // A restore needs only the package content API, which NuGet's service index calls the package base address.
      _server.MapGet("/shared-feed/index.json", (HttpRequest request) =>
                        Results.Json(new Dictionary<string, object>
                                     {
                                        ["version"] = "3.0.0",
                                        ["resources"] = new[] { new Dictionary<string, string> { ["@id"] = $"{request.Scheme}://{request.Host}/shared-feed/flatcontainer/", ["@type"] = "PackageBaseAddress/3.0.0" } }
                                     }));
      _server.MapGet("/shared-feed/sleet.packageindex.json", () =>
                        Results.Json(new { packages = _nupkgs.ToDictionary(it => it.Key, it => it.Value.Keys.ToArray(), StringComparer.OrdinalIgnoreCase) }));
      _server.MapGet("/shared-feed/flatcontainer/{id}/index.json", (string id) =>
                        _nupkgs.TryGetValue(id, out var versions)
                           ? Results.Json(new { versions = versions.Keys.OrderBy(it => it, StringComparer.Ordinal).ToArray() })
                           : Results.NotFound());
      _server.MapGet("/shared-feed/flatcontainer/{id}/{version}/{file}", (string id, string version, string file) =>
                        _nupkgs.TryGetValue(id, out var versions) && versions.TryGetValue(version, out var nupkg)
                           ? file.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase) ? Results.Bytes(ManifestIn(nupkg), "application/octet-stream") : Results.Bytes(nupkg, "application/octet-stream")
                           : Results.NotFound());
      _server.Start();
      Address = _server.Urls.Single() + "/shared-feed/";
   }

   /// <summary>The feed's address, such as <c>http://127.0.0.1:50123/shared-feed/</c>.</summary>
   public string Address { get; }

   /// <summary>Its service index, which a NuGet.config names as a package source.</summary>
   public string ServiceIndex => $"{Address}index.json";

   public static SharedFeedStandIn Start() => new();

   /// <summary>Publishes version <paramref name="version"/> of package <paramref name="id"/>, the <paramref name="nupkg"/>.</summary>
   public void Publish(string id, string version, byte[] nupkg) =>
      _nupkgs.GetOrAdd(id, _ => new ConcurrentDictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase))[version] = nupkg;

   /// <summary>
   /// Has the stand-in answer its next read with HTTP 503 Service Unavailable, as the shared feed answered a read of C-SimulateRelease's<br/>
   /// on 2026-12-11, and answer as before after it.
   /// </summary>
   public void AnswerTheNextReadWithAServerError() => Interlocked.Exchange(ref _answersTheNextReadWithAServerError, 1);

   public void Dispose() => ((IDisposable)_server).Dispose();

   static byte[] ManifestIn(byte[] nupkg)
   {
      using var archive = new ZipArchive(new MemoryStream(nupkg), ZipArchiveMode.Read);
      using var manifest = archive.Entries.Single(entry => !entry.FullName.Contains('/', StringComparison.Ordinal) && entry.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase)).Open();
      using var bytes = new MemoryStream();
      manifest.CopyTo(bytes);
      return bytes.ToArray();
   }
}
