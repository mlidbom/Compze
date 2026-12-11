using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReleaseScripts.Specifications.HttpReads;

/// <summary>
/// A local web server that answers its first reads late, after the timeout of a read that <see cref="HttpReadRun"/> makes has elapsed,<br/>
/// and the reads after them at once. Each answer says which read it answers, such as <c>answer to read 2</c>.
/// </summary>
sealed class LateAnsweringServer : IDisposable
{
   /// <summary>How long after a read the server answers it when it answers late: well after <see cref="HttpReadRun.TimeoutOfEachRead"/>.</summary>
   static readonly TimeSpan Lateness = HttpReadRun.TimeoutOfEachRead * 3;

   readonly WebApplication _server;
   int _readsGot;

   LateAnsweringServer(int readsAnsweredLate)
   {
      var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
      builder.Logging.ClearProviders();
      builder.WebHost.UseUrls("http://127.0.0.1:0");
      _server = builder.Build();
      _server.Use(async (context, next) =>
      {
         var path = $"port {context.Connection.LocalPort} {context.Request.Path}";
         ScriptScenarios.Probe.Write($"LateAnsweringServer request entered: {path}");
         var took = System.Diagnostics.Stopwatch.StartNew();
         await next(context);
         ScriptScenarios.Probe.Write($"LateAnsweringServer request answered after {took.ElapsedMilliseconds} ms: {path}");
      });
      _server.MapGet("/", async (HttpContext context) =>
      {
         var read = Interlocked.Increment(ref _readsGot);
         if(read <= readsAnsweredLate) await Task.Delay(Lateness, context.RequestAborted);
         return $"answer to read {read}";
      });
      _server.Start();
      Address = new Uri(_server.Urls.Single() + "/");
   }

   /// <summary>The server's address, such as <c>http://127.0.0.1:50123/</c>.</summary>
   public Uri Address { get; }

   /// <summary>How many reads the server got, those it answered late among them.</summary>
   public int ReadsGot => Volatile.Read(ref _readsGot);

   /// <summary>Starts a server that answers its first <paramref name="readsAnsweredLate"/> reads late.</summary>
   public static LateAnsweringServer ThatAnswersLate(int readsAnsweredLate) => new(readsAnsweredLate);

   public void Dispose() => ((IDisposable)_server).Dispose();
}
