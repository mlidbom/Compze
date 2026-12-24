using System.Net;
using Compze.Hosting;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.Hosting;
using Xunit;
using static Compze.Tessaging.IntegrationSpecifications.Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>An endpoint that this process hosts over TCP, whose clients reset connections to it while the connections wait to be<br/>
/// accepted (<see cref="TcpConnectionResetsBeforeAccept"/>): every thread-pool thread of this process is held meanwhile<br/>
/// (<see cref="EveryThreadPoolThreadHeld"/>), so the endpoint accepts none of them, like an endpoint too busy to accept. On<br/>
/// Windows, accepting such a connection fails, for that connection alone: the endpoint goes on accepting the connections after it.</summary>
[Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
public class An_endpoint_listening_over_TCP_whose_clients_reset_connections_waiting_to_be_accepted : UniversalTestBase
{
   readonly IEndpointHost _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), MatrixBestEffortEnvironment.WithoutTopology());
   readonly BestEffortEndpoint _endpoint;

   public An_endpoint_listening_over_TCP_whose_clients_reset_connections_waiting_to_be_accepted() => _endpoint = _host.RegisterEndpoint(new RespondingEndpointDeclaration());

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await _host.StartAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public async Task a_client_connecting_after_them_receives_a_response()
   {
      Assert.SkipUnless(TestEnv.Transport == MatrixTransport.Tcp, "This specification resets TCP connections.");
      var listenAddress = new IPEndPoint(IPAddress.Parse(_endpoint.Address!.Uri.Host), _endpoint.Address.Uri.Port);
      EveryThreadPoolThreadHeld.Run(() => TcpConnectionResetsBeforeAccept.ResetPendingConnections(listenAddress));

      await using var client = await MatrixTypermediaClient.ConnectToAsync(_endpoint.Address, registrar => registrar.RequireIntegrationSpecificationTypeMappings());
      (await client.Navigator.GetAsync(new ResponderIdentityTuery())).AnsweredBy.Must().Be(RespondingEndpointDeclaration.Name);
   }
}
