using System.Net;
using System.Net.Sockets;
using Compze.Hosting.AcrossMachines;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.xUnitBDD;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.AcrossMachines;

public class When_the_first_address_of_the_registry_servers_host_name_does_not_answer
{
   [XF] public async Task it_connects_to_the_registry_server_on_the_other_loopback_address()
   {
      var addresses = (await Dns.GetHostAddressesAsync("localhost", TestContext.Current.CancellationToken)).Distinct().ToArray();
      Assert.SkipUnless(addresses.Length == 2 && addresses.All(IPAddress.IsLoopback), "This specification needs localhost to resolve to both loopback addresses.");

      await using var server = EndpointRegistryServer.StartListeningAt(new IPEndPoint(addresses[1], 0));
      using var unanswered = new TcpListener(addresses[0], server.ListensAt.Port);
      unanswered.Start(backlog: 1);

      //A backlog of one admits one connection on Windows and up to two on Linux. Nobody accepts either.
      using var first = StartAHandshake(unanswered);
      using var second = StartAHandshake(unanswered);
      using var pending = StartAHandshake(unanswered);
      pending.Poll(TimeSpan.FromMilliseconds(50), SelectMode.SelectWrite).Must().BeFalse();
      pending.Poll(0, SelectMode.SelectError).Must().BeFalse();

      await using var registry = NetworkEndpointRegistry.OpenOnServerAt("a server on the second address", new DnsEndPoint("localhost", server.ListensAt.Port));
      var announced = new EndpointAddress(new Uri("compze.tcp://192.0.2.1:1001/"));
      registry.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), announced);
      registry.AddressesListedOnceTheyAre(announced).Must().SequenceEqual([announced]);

      //Windows eventually refuses the pending handshake. The registry must have answered before then.
      pending.Poll(0, SelectMode.SelectError).Must().BeFalse();
      pending.Poll(0, SelectMode.SelectWrite).Must().BeFalse();
   }

   static Socket StartAHandshake(TcpListener listener)
   {
      var socket = new Socket(listener.Server.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      try
      {
         socket.Blocking = false;
         try { socket.Connect(listener.LocalEndpoint); }
         catch(SocketException pending) when(pending.SocketErrorCode == SocketError.WouldBlock) { }
         return socket;
      }
      catch
      {
         socket.Dispose();
         throw;
      }
   }
}
