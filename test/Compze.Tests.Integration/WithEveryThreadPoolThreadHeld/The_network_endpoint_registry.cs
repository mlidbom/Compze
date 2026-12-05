using System.Net;
using Compze.Hosting.AcrossMachines;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Integration.AcrossMachines;
using Compze.Tests.Integration.SameMachine;
using Compze.xUnitBDD;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>A <see cref="NetworkEndpointRegistry"/> opened while every thread-pool thread of this process is held<br/>
/// (<see cref="EveryThreadPoolThreadHeld"/>), as the DbPool service's client opens one within a test's first, synchronous,<br/>
/// reservation: it connects to its registry server and comes to list what is announced there on threads of its own. The<br/>
/// registry server runs in a process of its own, which serves it on its own pool.</summary>
[Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
public class The_network_endpoint_registry : UniversalTestBase
{
   const string RegistryName = "the registry opened with the pool held";

   readonly DirectoryInfo _workDirectory = Directory.CreateTempSubdirectory("network-endpoint-registry-with-the-pool-held-");
   readonly EndpointAddress _announcedAddress = new(new Uri("compze.tcp://192.0.2.1:1001/"));
   readonly List<NetworkEndpointRegistry> _registries = [];
   EndpointHostProcessHandle _registryServerProcess = null!;
   NetworkEndpointRegistry _announcingRegistry = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _registryServerProcess = EndpointHostProcessHandle.StartHostingARegistryServer(_workDirectory);
      _announcingRegistry = OpenTheRegistry();
      _announcingRegistry.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), _announcedAddress);
      _announcingRegistry.AddressesListedOnceTheyAre(_announcedAddress); //By now the server has the announcement.
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var registry in _registries) await registry.DisposeAsync();
      await _registryServerProcess.DisposeAsync();
      _workDirectory.Delete(recursive: true);
      await base.DisposeAsyncInternal();
   }

   NetworkEndpointRegistry OpenTheRegistry(EndPoint? serverAddress = null)
   {
      var registry = NetworkEndpointRegistry.OpenOnServerAt(RegistryName, serverAddress ?? _registryServerProcess.RegistryServerAddressOnceWritten());
      _registries.Add(registry);
      return registry;
   }

   [XF] public void one_opened_while_the_pool_is_held_lists_an_address_another_announced() =>
      EveryThreadPoolThreadHeld.Run(() => OpenTheRegistry().AddressesListedOnceTheyAre(_announcedAddress)).Must().SequenceEqual([_announcedAddress]);

   [XF] public void one_opened_by_host_name_while_the_pool_is_held_lists_an_address_another_announced()
   {
      var byName = new DnsEndPoint("localhost", _registryServerProcess.RegistryServerAddressOnceWritten().Port);
      EveryThreadPoolThreadHeld.Run(() => OpenTheRegistry(byName).AddressesListedOnceTheyAre(_announcedAddress)).Must().SequenceEqual([_announcedAddress]);
   }
}
