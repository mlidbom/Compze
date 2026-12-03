using System.Net.Sockets;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging._private.Transport.AspNetCore;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.xUnitMatrix;
using MatrixTransport = Compze.Tests.Infrastructure.Matrix.Transport;

namespace Compze.Tessaging.InternalSpecifications;

public class When_an_HTTP_peer_disconnects_during_discovery
{
   [PCT, Skip<MatrixTransport>([MatrixTransport.NamedPipes, MatrixTransport.Tcp], "Only the HTTP client reads the remote socket endpoint after connecting.")]
   public async Task discovery_retries_and_the_endpoints_meet()
   {
      using var http = new DisconnectOnFirstRequest();
      await using var host = CurrentTestsEndpointHost.Create();
      var discoverer = host.RegisterEndpoint(new Discoverer(http));
      var peer = host.RegisterEndpoint(new Peer());
      await discoverer.StartAsync();
      await peer.StartAsync();

      await host.AwaitEndpointsHaveMetEachOtherAsync();
      http.Requests.Must().BeGreaterThanOrEqualTo(2);
   }

   sealed class Discoverer(IHttpClientFactoryCE http) : BestEffortEndpointDeclaration<Discoverer>, IEndpointIdentity
   {
      readonly IHttpClientFactoryCE _http = http;
      public static string Name => nameof(Discoverer);
      public static EndpointId Id { get; } = new(Guid.Parse("883fda29-7ef7-422d-be70-b3b736851386"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.Register(Singleton.For<IHttpClientFactoryCE>().Instance(_http));
   }

   sealed class Peer : BestEffortEndpointDeclaration<Peer>, IEndpointIdentity
   {
      public static string Name => nameof(Peer);
      public static EndpointId Id { get; } = new(Guid.Parse("aa89fba4-48b6-404b-9124-e6c9b5761c27"));
   }

   ///<summary>Reproduces what <see cref="HttpClient"/> reports when the peer disconnects before its
   /// <see cref="Socket.RemoteEndPoint"/> can be read. Every subsequent request goes to the listening peer.</summary>
   sealed class DisconnectOnFirstRequest : HttpClientHandler, IHttpClientFactoryCE
   {
      int _requests;
      internal int Requests => Volatile.Read(ref _requests);
      public HttpClient CreateClient() => new(this, disposeHandler: false);
      public HttpClient CreateClientForSynchronousSends() => CreateClient();
      protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
         Interlocked.Increment(ref _requests) == 1
            ? throw new SocketException((int)SocketError.NotConnected)
            : base.SendAsync(request, cancellationToken);
   }
}
