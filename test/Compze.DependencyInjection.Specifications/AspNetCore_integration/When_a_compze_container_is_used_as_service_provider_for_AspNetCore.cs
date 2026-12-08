using System.Net;
using System.Net.Sockets;
using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
#pragma warning disable CA2234

namespace Compze.DependencyInjection.Specifications.AspNetCore_integration;

interface ICompzeSingletonService
{
   string Id { get; }
}

class CompzeSingletonService : ICompzeSingletonService
{
   public string Id { get; } = Guid.NewGuid().ToString();
}

interface ICompzeScopedService
{
   string Id { get; }
}

class CompzeScopedService : ICompzeScopedService
{
   public string Id { get; } = Guid.NewGuid().ToString();
}

class AspNetCoreTestServer : IAsyncDisposable
{
   readonly WebApplication _app;
   readonly HttpClient _client;

   AspNetCoreTestServer(WebApplication app, HttpClient client)
   {
      _app = app;
      _client = client;
   }

   ///<summary>Starts a server on the loopback address, at a port the operating system picks.</summary>
   ///<remarks>When Windows fails Kestrel's bind with <see cref="SocketError.NoBufferSpaceAvailable"/> (WSAENOBUFS, 10055), starts<br/>
   /// another server once more, as Compze.Tests.Infrastructure's <see cref="Compze.Tests.Infrastructure.Net.TcpListenerOnAFreePort"/><br/>
   /// does for a <see cref="TcpListener"/>, which says why.</remarks>
   public static async Task<AspNetCoreTestServer> StartAsync()
   {
      try
      {
         return await StartOnceAsync();
      }
      catch(SocketException bindFailure) when(bindFailure.SocketErrorCode == SocketError.NoBufferSpaceAvailable)
      {
         //hack: Windows' port tracker fails a bind to port 0 whose random pick is 65535 with WSAENOBUFS: here Kestrel's bind to
         //   127.0.0.1:0. See windows-port-tracker-fails-a-random-port in dev_docs/hacks-and-fragile-ways.md.
         return await StartOnceAsync();
      }
   }

   static async Task<AspNetCoreTestServer> StartOnceAsync()
   {
      var compzeBuilder = DependencyInjectionContainerFactory.CreateContainerBuilder();

      compzeBuilder.Registrar.Register(
         Singleton.For<ICompzeSingletonService>().CreatedBy(() => new CompzeSingletonService()),
         Scoped.For<ICompzeScopedService>().CreatedBy(() => new CompzeScopedService()));

      var builder = WebApplication.CreateBuilder();
      builder.WebHost.UseUrls("http://127.0.0.1:0");
      DependencyInjectionContainerFactory.UseAsServiceProviderFor(compzeBuilder, builder.Host);

      var app = builder.Build();

      app.MapGet("/singleton", (ICompzeSingletonService svc) => svc.Id);
      app.MapGet("/scoped", (ICompzeScopedService svc) => svc.Id);

      app.MapGet("/scoped-twice", (ICompzeScopedService svc1, HttpContext httpContext) =>
      {
         var svc2 = httpContext.RequestServices.GetService(typeof(ICompzeScopedService)) as ICompzeScopedService;
         return $"{svc1.Id}|{svc2!.Id}";
      });

      try
      {
         await app.StartAsync();
      }
      catch //Resource cleanup, not handling: a server that failed to start is disposed of, and the failure goes on.
      {
         await app.DisposeAsync();
         throw;
      }

      var url = app.Urls.First();
      var client = new HttpClient { BaseAddress = new Uri(url) };
      return new AspNetCoreTestServer(app, client);
   }

   public Task<string> GetStringAsync(string requestUri) => _client.GetStringAsync(requestUri);
   public Task<HttpResponseMessage> GetAsync(string requestUri) => _client.GetAsync(requestUri);

   public async ValueTask DisposeAsync()
   {
      _client.Dispose();
      await _app.DisposeAsync();
   }
}

public class When_a_compze_container_is_used_as_service_provider_for_AspNetCore
{
   public class singleton_services : When_a_compze_container_is_used_as_service_provider_for_AspNetCore
   {
      [DependencyInjectionContainerMatrix] public async Task returns_same_instance_across_multiple_requests()
      {
         await using var server = await AspNetCoreTestServer.StartAsync();
         var id1 = await server.GetStringAsync("/singleton");
         var id2 = await server.GetStringAsync("/singleton");
         id1.Must().Be(id2);
      }

      [DependencyInjectionContainerMatrix] public async Task returns_non_empty_value()
      {
         await using var server = await AspNetCoreTestServer.StartAsync();
         var id = await server.GetStringAsync("/singleton");
         id.Length.Must().BeGreaterThan(0);
      }
   }

   public class scoped_services : When_a_compze_container_is_used_as_service_provider_for_AspNetCore
   {
      [DependencyInjectionContainerMatrix] public async Task returns_different_instances_across_requests()
      {
         await using var server = await AspNetCoreTestServer.StartAsync();
         var id1 = await server.GetStringAsync("/scoped");
         var id2 = await server.GetStringAsync("/scoped");
         id1.Must().NotBe(id2);
      }

      [DependencyInjectionContainerMatrix] public async Task returns_same_instance_within_a_single_request()
      {
         await using var server = await AspNetCoreTestServer.StartAsync();
         var response = await server.GetStringAsync("/scoped-twice");
         var parts = response.Split('|');
         parts[0].Must().Be(parts[1]);
      }
   }

   public class aspnetcore_framework_services : When_a_compze_container_is_used_as_service_provider_for_AspNetCore
   {
      [DependencyInjectionContainerMatrix] public async Task server_responds_to_http_requests()
      {
         await using var server = await AspNetCoreTestServer.StartAsync();
         var response = await server.GetAsync("/singleton");
         response.StatusCode.Must().Be(HttpStatusCode.OK);
      }

      [DependencyInjectionContainerMatrix] public async Task non_existent_endpoint_returns_404()
      {
         await using var server = await AspNetCoreTestServer.StartAsync();
         var response = await server.GetAsync("/nonexistent");
         response.StatusCode.Must().Be(HttpStatusCode.NotFound);
      }
   }
}
