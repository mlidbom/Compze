using System.Net;
using Compze.Hosting.AcrossMachines;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Integration.AcrossMachines;
using Compze.xUnitBDD;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>An <see cref="EndpointRegistryServer"/> that this process runs, whose clients reset connections to it while the<br/>
/// connections wait to be accepted (<see cref="ConnectionsResetWhileWaitingToBeAccepted"/>): every thread-pool thread of this<br/>
/// process is held meanwhile (<see cref="EveryThreadPoolThreadHeld"/>), so the server accepts none of them, like a server too busy<br/>
/// to accept. On Windows, accepting such a connection fails, for that connection alone: the server goes on accepting the<br/>
/// connections after it.</summary>
[Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
public class An_endpoint_registry_server_whose_clients_reset_connections_waiting_to_be_accepted : UniversalTestBase
{
   const string RegistryName = "the registry opened after the resets";

   readonly EndpointRegistryServer _server = EndpointRegistryServer.StartListeningAt(new IPEndPoint(IPAddress.Loopback, port: 0));
   readonly EndpointAddress _announcedAddress = new(new Uri("compze.tcp://192.0.2.1:1001/"));
   readonly List<NetworkEndpointRegistry> _registries = [];

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      var announcingRegistry = OpenTheRegistry();
      announcingRegistry.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), _announcedAddress);
      announcingRegistry.AddressesListedOnceTheyAre(_announcedAddress); //By now the server has the announcement.
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var registry in _registries) await registry.DisposeAsync();
      await _server.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   NetworkEndpointRegistry OpenTheRegistry()
   {
      var registry = NetworkEndpointRegistry.OpenOnServerAt(RegistryName, _server.ListensAt);
      _registries.Add(registry);
      return registry;
   }

   [XF] public void a_registry_opened_after_them_lists_an_address_another_announced()
   {
      EveryThreadPoolThreadHeld.Run(() => ConnectionsResetWhileWaitingToBeAccepted.MakeTo(_server.ListensAt));
      OpenTheRegistry().AddressesListedOnceTheyAre(_announcedAddress).Must().SequenceEqual([_announcedAddress]);
   }
}
