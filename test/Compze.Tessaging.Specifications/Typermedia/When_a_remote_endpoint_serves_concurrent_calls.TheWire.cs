using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tessaging.Typermedia;
using static Compze.Must.MustActions;
using System.Text;
using System.Text.Json;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Specifications.Typermedia;

public partial class When_a_remote_endpoint_serves_concurrent_calls
{
   [PCT] public async Task a_legacy_client_receives_a_protocol_refusal_before_any_request_can_be_dispatched()
   {
      using var patience = new CancellationTokenSource(Patience);
      if(TheTransportIsAFramedConnectionTransport)
      {
         await using var oldClient = await HandPlayedClientConnection.OpenToAsync(_endpoint.Address!, patience.Token);
         await oldClient.Stream.WriteAsync(new byte[] { 6 }, patience.Token);
         try { (await oldClient.Stream.ReadAsync(new byte[1], patience.Token)).Must().Be(0); }
         catch(IOException) {} //The server closed on the legacy first byte.
      }
      else
      {
         using var http = new HttpClient();
         using var body = new StringContent("{}");
         using var response = await http.PostAsync(new Uri(_endpoint.Address!.Uri, "internal/endpoint-discovery/query"), body, patience.Token);
         response.StatusCode.Must().Be(HttpStatusCode.UpgradeRequired);
         using var bodyOfVersion2 = new StringContent("{}");
         using var responseToVersion2 = await http.PostAsync(new Uri(_endpoint.Address!.Uri, "compze/v2/internal/endpoint-discovery/query"), bodyOfVersion2, patience.Token);
         responseToVersion2.StatusCode.Must().Be(HttpStatusCode.UpgradeRequired);
      }
      _server.Posts.Must().Be(0);
   }

   [PCT] public async Task over_HTTP_a_request_on_a_route_of_an_earlier_or_a_later_version_is_refused_with_the_endpoints_version_before_it_can_be_dispatched()
   {
      Xunit.Assert.SkipWhen(TheTransportIsAFramedConnectionTransport, "A framed-connection transport has no routes: its endpoint tells its version in its preface.");
      using var patience = new CancellationTokenSource(Patience);
      using var http = new HttpClient();
      foreach(var version in new[] { 2, 4 })
      {
         using var body = new StringContent("{}");
         using var refusal = await http.PostAsync(new Uri(_endpoint.Address!.Uri, $"compze/v{version}/internal/endpoint-discovery/query"), body, patience.Token);
         new { Version = version, Status = refusal.StatusCode, EndpointsVersion = string.Join(",", refusal.Headers.TryGetValues("Compze-Protocol", out var versions) ? versions : []) }
           .Must().Satisfy(it => it.Status == HttpStatusCode.UpgradeRequired && it.EndpointsVersion == "3");
      }
      _server.Posts.Must().Be(0);
   }

   [PCT] public async Task a_legacy_pipe_address_is_declined_before_connect_and_an_unmarked_HTTP_503_is_ambiguous()
   {
      if(TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.Tcp) return; //A TCP address does not say which version its server speaks: none of them is a legacy one.
      using var patience = new CancellationTokenSource(Patience);
      if(TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes)
      {
         var oldName = $"Compze.{Guid.NewGuid():N}";
         await using var oldServer = new NamedPipeServerStream(oldName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
         await InvokingAsync(() => _client.ConnectAsync(new EndpointAddress(new Uri($"compze.pipe://localhost/{oldName}"))))
              .Must().ThrowAsync<TessageNotExecutedException>();
         oldServer.IsConnected.Must().BeFalse();
      }
      else
      {
         using var listener = new TcpListener(IPAddress.Loopback, 0);
         listener.Start();
         var connecting = _client.ConnectAsync(new EndpointAddress(new Uri($"http://{listener.LocalEndpoint}/")));
         using var incoming = await listener.AcceptTcpClientAsync(patience.Token);
         var stream = incoming.GetStream();
         using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
         while(await reader.ReadLineAsync(patience.Token) is { Length: > 0 }) {}
         await stream.WriteAsync("HTTP/1.1 503 Service Unavailable\r\nContent-Length: 0\r\n\r\n"u8.ToArray(), patience.Token);
         await InvokingAsync(() => connecting).Must().ThrowAsync<TessageOutcomeUnknownException>();
      }
   }

   [PCT] public async Task a_reconnected_framed_connection_client_can_cancel_a_queued_request_while_its_old_handlers_still_occupy_the_entire_window()
   {
      if(!TheTransportIsAFramedConnectionTransport) return;
      var instance = Guid.NewGuid();
      var typeId = _endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(GreetingTuery)).CanonicalString;
      using var patience = new CancellationTokenSource(Patience);
      var token = patience.Token;
      var names = Enumerable.Range(1, 64).Select(id => $"old-{id}").ToArray();
      try
      {
         await using(var first = await HandPlayedClientConnection.OpenToAsync(_endpoint.Address!, token))
         {
            await first.IntroduceAndBeAcceptedAsync(instance, connectionNumber: 1, token);
            for(var index = 0; index < names.Length; index++) await WriteTueryAsync(first, (ulong)index + 1, names[index]);
            await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(token);
         }

         await using var next = await HandPlayedClientConnection.OpenToAsync(_endpoint.Address!, token);
         await next.IntroduceAndBeAcceptedAsync(instance, connectionNumber: 2, token);
         await WriteTueryAsync(next, 1, "next");
         await WriteTueryAsync(next, 2, "cancel before execution");
         await next.WriteFrameAsync(3, 0, 2, writer => writer.Write((ushort)0), token);
         (await next.ReadOutcomeAsync(token)).Must().Be((2UL, (byte)5));
         _server.Call("next").Entered.Task.IsCompleted.Must().BeFalse();
         _server.Call("cancel before execution").Entered.Task.IsCompleted.Must().BeFalse();

         _server.Call(names[0]).Release.TrySetResult();
         await _server.Call("next").Entered.Task.WaitAsync(token);
         _server.Call("next").Release.TrySetResult();
         (await next.ReadOutcomeAsync(token)).Must().Be((1UL, (byte)1));
      }
      finally { _server.ReleaseAll(); }

      async Task WriteTueryAsync(HandPlayedClientConnection connection, ulong id, string name) =>
         await connection.Stream.WriteAsync(FramedConnectionWire.TueryFrame(id, typeId, nameof(GreetingTuery), JsonSerializer.Serialize(new GreetingTuery { Name = name })), token);
   }

   [PCT] public async Task a_call_waiting_for_capacity_moves_to_the_replacement_while_the_written_call_stays_unknown()
   {
      if(!TheTransportIsAFramedConnectionTransport) return;
      await using var peer = HandPlayedPeer.OfTheCurrentTestsTransport();
      var address = peer.Address;
      using var patience = new CancellationTokenSource(Patience);
      var token = patience.Token;

      var written = _client.ConnectAsync(address);
      await peer.AcceptExchangesAsync(window: 1, token);
      await peer.ReadRequestIdAsync(token);
      var waiting = _client.ConnectAsync(address);
      waiting.IsCompleted.Must().BeFalse();
      peer.DropConnection();
      await InvokingAsync(() => written.WaitAsync(token)).Must().ThrowAsync<TessageOutcomeUnknownException>();

      await peer.AcceptExchangesAsync(window: 1, token);
      var replacementId = await peer.ReadRequestIdAsync(token);
      await peer.WriteFrameAsync(2, 3, replacementId, writer => writer.Write((ushort)0), token);
      await InvokingAsync(() => waiting.WaitAsync(token)).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();

   }

   [PCT] public async Task callers_waiting_for_a_retired_handshake_share_one_replacement_connection()
   {
      if(!TheTransportIsAFramedConnectionTransport) return;
      await using var peer = HandPlayedPeer.OfTheCurrentTestsTransport();
      var address = peer.Address;
      using var patience = new CancellationTokenSource(Patience);
      var token = patience.Token;

      var first = _client.ConnectAsync(address);
      await peer.AcceptConnectionAndReadIntroductionAsync(token);
      var second = _client.ConnectAsync(address);
      peer.DropConnection();
      await peer.AcceptExchangesAsync(window: 2, token);

      var firstId = await peer.ReadRequestIdAsync(token);
      var secondId = await peer.ReadRequestIdAsync(token);
      (firstId != secondId).Must().BeTrue();
      await peer.WriteFrameAsync(2, 3, secondId, writer => writer.Write((ushort)0), token);
      await peer.WriteFrameAsync(2, 3, firstId, writer => writer.Write((ushort)0), token);
      await InvokingAsync(() => first.WaitAsync(token)).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
      await InvokingAsync(() => second.WaitAsync(token)).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
   }

   static bool TheTransportIsAFramedConnectionTransport => FramedConnectionWire.IsSpokenByTheCurrentTestsTransport;
}
