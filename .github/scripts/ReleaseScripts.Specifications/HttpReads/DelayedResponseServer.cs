using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ReleaseScripts.Specifications.HttpReads;

/// <summary>
/// A local web server that delays its first responses beyond the timeout set by <see cref="HttpReadRun"/>.<br/>
/// Subsequent responses are immediate. Each identifies its request, such as <c>response to read 2</c>.
/// </summary>
sealed class DelayedResponseServer : IDisposable
{
   /// <summary>The initial response delay, well beyond <see cref="HttpReadRun.DelayedResponseTimeout"/>.</summary>
   static readonly TimeSpan ResponseDelay = HttpReadRun.DelayedResponseTimeout * 3;

   readonly WebApplication _server;
   int _requestCount;

   DelayedResponseServer(int delayedResponseCount)
   {
      var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
      builder.Logging.ClearProviders();
      builder.WebHost.UseUrls("http://127.0.0.1:0");
      _server = builder.Build();
      _server.MapGet("/", async (HttpContext context) =>
      {
         var read = Interlocked.Increment(ref _requestCount);
         if(read <= delayedResponseCount) await Task.Delay(ResponseDelay, context.RequestAborted);
         return $"response to read {read}";
      });
      _server.Start();
      Address = new Uri(_server.Urls.Single() + "/");
   }

   /// <summary>The server's address, such as <c>http://127.0.0.1:50123/</c>.</summary>
   public Uri Address { get; }

   /// <summary>The request count, including requests with delayed responses.</summary>
   public int RequestCount => Volatile.Read(ref _requestCount);

   /// <summary>Starts a server that delays its first <paramref name="delayedResponseCount"/> responses.</summary>
   public static DelayedResponseServer Start(int delayedResponseCount) => new(delayedResponseCount);

   public void Dispose() => ((IDisposable)_server).Dispose();
}
