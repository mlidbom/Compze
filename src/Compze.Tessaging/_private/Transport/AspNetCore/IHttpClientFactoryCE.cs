using System.Net;
using System.Net.Sockets;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport.AspNetCore;

interface IHttpClientFactoryCE
{
   HttpClient CreateClient();

   ///<summary>A client for <see cref="HttpClient.Send(HttpRequestMessage, CancellationToken)"/> alone: its handler's connections<br/>
   /// are used with blocking calls only, from the connect on, so that a synchronous send on one needs no thread-pool thread.</summary>
   HttpClient CreateClientForSynchronousSends();
}

static class HttpClientFactoryCERegistrar
{
   ///<summary>Registers the endpoint's one <see cref="IHttpClientFactoryCE"/>. Guarded so that every HTTP transport registration<br/>
   /// demands it itself — a composing layer never registers it.</summary>
   public static IComponentRegistrar HttpClientFactoryCEIfNotRegistered(this IComponentRegistrar registrar)
      => registrar.IsRegistered<IHttpClientFactoryCE>()
            ? registrar
            : registrar.Register(HttpClientFactoryCE.RegisterWith);
}

///<summary>Hands out the <see cref="HttpClient"/>s that the HTTP transport posts its requests through. They share one<br/>
/// handler, and so its pool of connections. A connection notices a peer machine that vanished as<br/>
/// <see cref="VanishedMachineDetection"/> describes, as the TCP transport's do.</summary>
class HttpClientFactoryCE : IHttpClientFactoryCE
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(
         Singleton.For<IHttpClientFactoryCE>().CreatedBy(() => new HttpClientFactoryCE()));

   HttpClientFactoryCE() {}

   public HttpClient CreateClient() => new(Handler, disposeHandler: false);

   public HttpClient CreateClientForSynchronousSends() => new(SynchronousSendsHandler, disposeHandler: false);

   static readonly SocketsHttpHandler Handler = new()
                                                {
                                                   AllowAutoRedirect = false,
                                                   PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                                                   ConnectTimeout = VanishedMachineDetection.PatienceForTheConnect,
                                                   ConnectCallback = ConnectWithKeepaliveAsync
                                                };

   ///<summary>The handler of synchronous sends. No asynchronous call may ever touch its connections: on Linux a socket once used<br/>
   /// asynchronously makes its synchronous calls wait for a pool thread, and anywhere, a synchronous request on a connection<br/>
   /// with an asynchronous read pending waits for that read. So it connects with a blocking call<br/>
   /// (<see cref="ConnectedBlockingWithKeepalive"/>), and it has neither an idle limit nor a lifetime for its connections: with<br/>
   /// either, the pool's scavenger starts an asynchronous zero-byte read on every idle connection, to tell whether the server<br/>
   /// closed it. A connection the server closed is found when a send takes it, which polls it synchronously.</summary>
   static readonly SocketsHttpHandler SynchronousSendsHandler = new()
                                                                {
                                                                   AllowAutoRedirect = false,
                                                                   PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
                                                                   PooledConnectionLifetime = Timeout.InfiniteTimeSpan,
                                                                   ConnectTimeout = VanishedMachineDetection.PatienceForTheConnect,
                                                                   ConnectCallback = (context, cancellationToken) => ValueTask.FromResult(ConnectedBlockingWithKeepalive(context.DnsEndPoint, cancellationToken))
                                                                };

   ///<summary>Connects as <see cref="SocketsHttpHandler"/> does by default, with Nagle's algorithm off, and turns TCP keepalive<br/>
   /// on for the connection (<see cref="VanishedMachineDetection.TurnKeepaliveOn"/>). <see cref="SocketsHttpHandler.ConnectTimeout"/><br/>
   /// bounds the connect: it cancels <paramref name="cancellationToken"/> when it runs out.</summary>
   static async ValueTask<Stream> ConnectWithKeepaliveAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
   {
      //todo: Verify that keepalive ends an HTTP request to a machine that vanished, within about ten seconds rather than at
      //   the call's deadline (Magnus, 2026-12-02). One machine can't show it: its operating system answers the probes. The
      //   across-machines lab can, once its program serves over HTTP too and its guest is given the ASP.NET Core runtime:
      //   hold its conversation over HTTP while the lab machine vanishes (C-VM-ConverseWhileTheLabMachineVanishes verifies
      //   it so for TCP).
#pragma warning disable CA2000 // The returned NetworkStream owns the socket and closes it when disposed, and the catch closes it if no stream came to: an ownership the analyzer cannot follow into NetworkStream.
      var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
#pragma warning restore CA2000
      try
      {
         socket.NoDelay = true;
         await socket.ConnectAsync(context.DnsEndPoint, cancellationToken).caf();
         VanishedMachineDetection.TurnKeepaliveOn(socket);
         return new NetworkStream(socket, ownsSocket: true);
      }
      catch //Resource cleanup, not handling: no stream came to own the socket, so nothing else will close it.
      {
         socket.Dispose();
         throw;
      }
   }

   ///<summary>Connects as <see cref="ConnectWithKeepaliveAsync"/> does, with a blocking connect, which disposing the socket ends<br/>
   /// when <paramref name="cancellationToken"/> is cancelled, as .NET's own synchronous connect does.</summary>
   static Stream ConnectedBlockingWithKeepalive(DnsEndPoint serverListensAt, CancellationToken cancellationToken)
   {
#pragma warning disable CA2000 // The returned NetworkStream owns the socket and closes it when disposed, and the catch closes it if no stream came to: an ownership the analyzer cannot follow into NetworkStream.
      var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
#pragma warning restore CA2000
      try
      {
         socket.NoDelay = true;
         using(cancellationToken.Register(socket.Dispose))
            socket.Connect(serverListensAt);
         VanishedMachineDetection.TurnKeepaliveOn(socket);
         return new NetworkStream(socket, ownsSocket: true);
      }
      catch //Resource cleanup, not handling: no stream came to own the socket, so nothing else will close it.
      {
         socket.Dispose();
         throw;
      }
   }
}
