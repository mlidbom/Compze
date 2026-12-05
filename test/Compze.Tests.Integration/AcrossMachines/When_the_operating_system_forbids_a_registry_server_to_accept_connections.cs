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

///<summary>An <see cref="EndpointRegistryServer"/> serves a registry opened on it. Then the operating system forbids the server's<br/>
/// process to accept connections, as the system's firewall forbidding them would, and a client connects: accepting the<br/>
/// connection fails. A server that can't accept is broken, so it stops at once, as disposal stops it, and its<br/>
/// <see cref="EndpointRegistryServer.Stopped"/> task fails with what accepting failed with.</summary>
///<remarks>The server runs in a process of its own, which forbids itself to accept when this specification asks it to.</remarks>
///<remarks>Only on Linux: no Windows process can have the system forbid it to accept, and nothing else that a specification can do<br/>
/// makes accepting fail there.</remarks>
public class When_the_operating_system_forbids_a_registry_server_to_accept_connections : UniversalTestBase
{
   const string OnlyLinuxLetsAProcessForbidItselfToAccept = "Only Linux lets a process forbid itself to accept connections.";
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   readonly DirectoryInfo _workDirectory = Directory.CreateTempSubdirectory("registry-server-forbidden-to-accept-");
   readonly EndpointAddress _announcedAddress = new(new Uri("compze.tcp://192.0.2.1:1001/"));
   EndpointHostProcessHandle? _serverProcess;
   NetworkEndpointRegistry? _registryOpenedBefore;
   Socket? _client;
   IPEndPoint _serverListensAt = null!;
   string _typeOfWhatStoppedTheServer = null!;

   public static bool OnLinux => OperatingSystem.IsLinux();

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      if(!OnLinux) return;

      _serverProcess = EndpointHostProcessHandle.StartHostingARegistryServer(_workDirectory, canBeForbiddenToAccept: true);
      _serverListensAt = _serverProcess.RegistryServerAddressOnceWritten();
      _registryOpenedBefore = NetworkEndpointRegistry.OpenOnServerAt("the registry opened before", _serverListensAt);
      _registryOpenedBefore.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), _announcedAddress);
      _registryOpenedBefore.AddressesListedOnceTheyAre(_announcedAddress); //By now the server serves the registry.

      using var patience = new CancellationTokenSource(Patience);
      await _serverProcess.ForbidItsRegistryServerToAcceptAsync(patience.Token);
      await ConnectAClientAsync(patience.Token);
      _typeOfWhatStoppedTheServer = await _serverProcess.TypeOfWhatStoppedTheRegistryServerAsync(patience.Token);
   }

   ///<summary>Connects <see cref="_client"/> to the server, whose attempt to accept the connection then fails.</summary>
   ///<remarks>The operating system makes the connection without the server: it waits in the listener's queue until the server<br/>
   /// accepts it, and the connect completes meanwhile. But accepting it fails, so the server stops and closes its listener, and the<br/>
   /// operating system then resets the connections in the listener's queue. This process may look at its connect only after that,<br/>
   /// such as when its thread pool is busy, and the connect then fails with <see cref="SocketError.ConnectionReset"/>. Either way<br/>
   /// the connection was made: a connection the server had refused would fail with <see cref="SocketError.ConnectionRefused"/>.</remarks>
   async Task ConnectAClientAsync(CancellationToken patience)
   {
      _client = new Socket(_serverListensAt.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      var outcome = "made";
      var started = System.Diagnostics.Stopwatch.GetTimestamp();
      try { await _client.ConnectAsync(_serverListensAt, patience); }
      catch(SocketException reset) when(reset.SocketErrorCode == SocketError.ConnectionReset) { outcome = "reset"; }
      //Hunt only: the hunt's workflow tallies these lines.
      var tally = Path.Combine(Environment.GetEnvironmentVariable("RUNNER_TEMP") ?? Path.GetTempPath(), "registry-server-connects.txt");
      await File.AppendAllTextAsync(tally, $"{outcome} {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:F1} ms {Xunit.TestContext.Current.Test?.TestDisplayName}{Environment.NewLine}");
   }

   protected override async Task DisposeAsyncInternal()
   {
      _client?.Dispose();
      if(_registryOpenedBefore != null) await _registryOpenedBefore.DisposeAsync();
      if(_serverProcess != null) await _serverProcess.DisposeAsync();
      _workDirectory.Delete(recursive: true);
      await base.DisposeAsyncInternal();
   }

   [XF(Skip = OnlyLinuxLetsAProcessForbidItselfToAccept, SkipUnless = nameof(OnLinux))]
   public void the_servers_Stopped_task_fails_with_the_SocketException_accepting_failed_with() =>
      _typeOfWhatStoppedTheServer.Must().Be(typeof(SocketException).FullName);

   [XF(Skip = OnlyLinuxLetsAProcessForbidItselfToAccept, SkipUnless = nameof(OnLinux))]
   public void the_registry_opened_before_lists_no_address() => _registryOpenedBefore!.AddressesListedOnceTheyAre().Must().BeEmpty();

   [XF(Skip = OnlyLinuxLetsAProcessForbidItselfToAccept, SkipUnless = nameof(OnLinux))]
   public async Task the_server_refuses_connections()
   {
      using var anotherClient = new Socket(_serverListensAt.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      (await InvokingAsync(async () => await anotherClient.ConnectAsync(_serverListensAt)).Must().ThrowAsync<SocketException>())
        .Which.SocketErrorCode.Must().Be(SocketError.ConnectionRefused);
   }
}
