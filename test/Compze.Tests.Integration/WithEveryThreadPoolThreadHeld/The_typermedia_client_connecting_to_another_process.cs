using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.SameMachine;
using Compze.Tests.SameMachine.EndpointHostProcess;
using Compze.TypeIdentifiers.DependencyInjection;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>A pure client (<see cref="TypermediaClient"/>) connecting to an endpoint that a process of its own hosts, at the address the<br/>
/// endpoint announced in the shared registry, as the DbPool service's client connects to the service: its synchronous<br/>
/// <see cref="TypermediaClient.Connect"/> runs while every thread-pool thread of this process is held<br/>
/// (<see cref="EveryThreadPoolThreadHeld"/>). It opens the client's first connection to the endpoint, and is answered on the calling<br/>
/// thread. The endpoint host process serves it on its own pool.</summary>
[Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
public class The_typermedia_client_connecting_to_another_process : Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry
{
   TypermediaClient _client = null!;
   EndpointAddress _endpointHostProcessAddress = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _endpointHostProcessAddress = AddressTheEndpointHostProcessAnnounced();
      _client = CurrentTestsTypermediaClient.Build(registrar => registrar.RequireMappedTypesFromAssemblyContaining<TueryAskedByTheSpecificationProcess>());
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void a_synchronous_Connect_opens_a_connection_to_the_endpoint_there_and_routes_the_tueries_it_advertises_to_it()
   {
      Assert.SkipWhen(TestEnv.Transport == Transport.AspNetCore,
                      "Over HTTP, .NET opens every new connection on the thread pool, which a first Connect needs: accepted for HTTP, topic 274330df508746019883f3673acaf4b2.");
      EveryThreadPoolThreadHeld.Run(() =>
                                {
                                   _client.Connect(_endpointHostProcessAddress);
                                   return _client.Navigator.Get(new TueryAskedByTheSpecificationProcess());
                                })
                               .AnsweredBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);
   }

   [PCT] public void a_synchronous_TCP_Connect_by_host_name_routes_a_tuery_to_the_endpoint()
   {
      Assert.SkipUnless(TestEnv.Transport == Transport.Tcp, "This specification connects to a TCP endpoint by host name.");
      var byName = new EndpointAddress(new UriBuilder(_endpointHostProcessAddress.Uri) { Host = "localhost" }.Uri);
      EveryThreadPoolThreadHeld.Run(() =>
                                {
                                   _client.Connect(byName);
                                   return _client.Navigator.Get(new TueryAskedByTheSpecificationProcess());
                                })
                               .AnsweredBy.Must().Be(EndpointHostProcessEndpointIdentity.Name);
   }
}
