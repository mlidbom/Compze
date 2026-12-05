using System.Net;
using System.Net.Sockets;
using Compze.Hosting.AcrossMachines;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure;
using Compze.Tests.Integration.SameMachine;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.AcrossMachines;

///<summary>An <see cref="EndpointRegistryServer"/> whose process may open only a few more files once the server listens: on Linux,<br/>
/// where a process's limit on open files counts its sockets too. A registry is opened on the server, and then clients connect<br/>
/// until the server's process can open no socket for the next connection, so that accepting it fails, as it would for a server<br/>
/// whose process has run out of file descriptors. A server that can't accept is broken, so it stops at once, as disposal stops<br/>
/// it, and its <see cref="EndpointRegistryServer.Stopped"/> task fails with what accepting failed with.</summary>
///<remarks>The server runs in a process of its own, whose limit the specifications' process doesn't share.</remarks>
///<remarks>Only on Linux: a Windows process has no limit on how many sockets it has open, and nothing else that a specification<br/>
/// can do makes accepting fail there.</remarks>
public class When_clients_connect_to_a_registry_server_until_its_process_may_open_no_more_files : UniversalTestBase
{
   const string OnlyLinuxLimitsTheSocketsOfAProcess = "Only Linux limits how many sockets a process may have open.";
   const int FilesTheServersProcessMayOpenOnceListening = 4;
   const int MostClientsToConnect = 1000;
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   readonly DirectoryInfo _workDirectory = Directory.CreateTempSubdirectory("registry-server-that-may-open-no-more-files-");
   readonly EndpointAddress _announcedAddress = new(new Uri("compze.tcp://192.0.2.1:1001/"));
   readonly List<Socket> _clients = [];
   EndpointHostProcessHandle? _serverProcess;
   NetworkEndpointRegistry? _registryOpenedBefore;
   IPEndPoint _serverListensAt = null!;
   string _typeOfWhatStoppedTheServer = null!;

   public static bool OnLinux => OperatingSystem.IsLinux();

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      if(!OnLinux) return;

      _serverProcess = EndpointHostProcessHandle.StartHostingARegistryServer(_workDirectory, FilesTheServersProcessMayOpenOnceListening);
      _serverListensAt = _serverProcess.RegistryServerAddressOnceWritten();
      _registryOpenedBefore = NetworkEndpointRegistry.OpenOnServerAt("the registry opened before", _serverListensAt);
      _registryOpenedBefore.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), _announcedAddress);
      _registryOpenedBefore.AddressesListedOnceTheyAre(_announcedAddress); //By now the server serves the registry.

      await ConnectClientsUntilOneIsRefusedAsync();
      using var patience = new CancellationTokenSource(Patience);
      _typeOfWhatStoppedTheServer = await _serverProcess.TypeOfWhatStoppedTheRegistryServerAsync(patience.Token);
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var client in _clients) client.Dispose();
      if(_registryOpenedBefore != null) await _registryOpenedBefore.DisposeAsync();
      if(_serverProcess != null) await _serverProcess.DisposeAsync();
      _workDirectory.Delete(recursive: true);
      await base.DisposeAsyncInternal();
   }

   [XF(Skip = OnlyLinuxLimitsTheSocketsOfAProcess, SkipUnless = nameof(OnLinux))]
   public void the_servers_Stopped_task_fails_with_the_SocketException_accepting_failed_with() =>
      _typeOfWhatStoppedTheServer.Must().Be(typeof(SocketException).FullName);

   [XF(Skip = OnlyLinuxLimitsTheSocketsOfAProcess, SkipUnless = nameof(OnLinux))]
   public void the_registry_opened_before_lists_no_address() => _registryOpenedBefore!.AddressesListedOnceTheyAre().Must().BeEmpty();

   [XF(Skip = OnlyLinuxLimitsTheSocketsOfAProcess, SkipUnless = nameof(OnLinux))]
   public async Task the_server_refuses_connections()
   {
      using var client = new Socket(_serverListensAt.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      (await InvokingAsync(async () => await client.ConnectAsync(_serverListensAt)).Must().ThrowAsync<SocketException>())
        .Which.SocketErrorCode.Must().Be(SocketError.ConnectionRefused);
   }

   ///<summary>Connects clients, each over a connection of its own that says nothing, until the server refuses one, as it does<br/>
   /// once it has stopped, or <see cref="MostClientsToConnect"/> have connected. A connection completes before the server<br/>
   /// accepts it, so clients go on connecting after accepting has failed, until the server stops listening.</summary>
   async Task ConnectClientsUntilOneIsRefusedAsync()
   {
      while(_clients.Count < MostClientsToConnect)
      {
         var client = new Socket(_serverListensAt.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
         _clients.Add(client);
         try
         {
            await client.ConnectAsync(_serverListensAt);
         }
         catch(SocketException refused) when(refused.SocketErrorCode == SocketError.ConnectionRefused)
         {
            return;
         }
      }
   }
}
