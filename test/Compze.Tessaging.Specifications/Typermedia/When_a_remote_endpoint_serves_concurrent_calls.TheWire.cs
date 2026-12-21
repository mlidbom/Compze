using System.IO.Pipes;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tessaging.Typermedia;
using static Compze.Must.MustActions;
using System.Text.Json;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.Specifications.Typermedia;

public partial class When_a_remote_endpoint_serves_concurrent_calls
{
   [PCT] public async Task a_legacy_client_receives_a_protocol_rejection_before_any_request_can_be_dispatched()
   {
      using var timeout = new CancellationTokenSource(CallTimeout);
      await using(var oldClient = await TestClientConnection.OpenAsync(_endpoint.Address!, timeout.Token))
      {
         await oldClient.Stream.WriteAsync(new byte[] { 6 }, timeout.Token);
         try { (await oldClient.Stream.ReadAsync(new byte[1], timeout.Token)).Must().Be(0); }
         catch(IOException) {} //The server closed on the legacy first byte.
      }
      _server.Posts.Must().Be(0);
   }

   [PCT] public async Task a_legacy_pipe_address_is_declined_before_connect()
   {
      Xunit.Assert.SkipUnless(FramedConnectionWire.UsesNamedPipes, "A TCP address does not say which version its server speaks: none of them is a legacy one.");
      var oldName = $"Compze.{Guid.NewGuid():N}";
      await using var oldServer = new NamedPipeServerStream(oldName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
      await InvokingAsync(() => _client.ConnectAsync(new EndpointAddress(new Uri($"compze.pipe://localhost/{oldName}"))))
           .Must().ThrowAsync<TessageNotExecutedException>();
      oldServer.IsConnected.Must().BeFalse();
   }

   [PCT] public async Task a_reconnected_framed_connection_client_can_cancel_a_queued_request_while_its_old_handlers_still_occupy_the_entire_window()
   {
      var instance = Guid.NewGuid();
      var typeId = _endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(GreetingTuery)).CanonicalString;
      using var timeout = new CancellationTokenSource(CallTimeout);
      var token = timeout.Token;
      var names = Enumerable.Range(1, 64).Select(id => $"old-{id}").ToArray();
      try
      {
         await using(var first = await TestClientConnection.OpenAsync(_endpoint.Address!, token))
         {
            await first.IntroduceAndAwaitAcceptanceAsync(instance, connectionNumber: 1, token);
            for(var index = 0; index < names.Length; index++) await WriteTueryAsync(first, (ulong)index + 1, names[index]);
            await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(token);
         }

         await using var next = await TestClientConnection.OpenAsync(_endpoint.Address!, token);
         await next.IntroduceAndAwaitAcceptanceAsync(instance, connectionNumber: 2, token);
         await WriteTueryAsync(next, 1, "next");
         await WriteTueryAsync(next, 2, "cancel before execution");
         await next.WriteFrameAsync(3, 0, 2, writer => writer.Write((ushort)0), token);
         (await next.ReadOutcomeAsync(token)).Must().Be((2UL, FramedConnectionWire.RejectedBeforeExecution));
         _server.Call("next").Entered.Task.IsCompleted.Must().BeFalse();
         _server.Call("cancel before execution").Entered.Task.IsCompleted.Must().BeFalse();

         _server.Call(names[0]).Release.TrySetResult();
         await _server.Call("next").Entered.Task.WaitAsync(token);
         _server.Call("next").Release.TrySetResult();
         (await next.ReadOutcomeAsync(token)).Must().Be((1UL, (byte)1));
      }
      finally { _server.ReleaseAll(); }

      async Task WriteTueryAsync(TestClientConnection connection, ulong id, string name) =>
         await connection.Stream.WriteAsync(FramedConnectionWire.EncodeTueryFrame(id, typeId, nameof(GreetingTuery), JsonSerializer.Serialize(new GreetingTuery { Name = name })), token);
   }

   [PCT] public async Task a_call_waiting_for_capacity_moves_to_the_replacement_while_the_written_call_stays_unknown()
   {
      await using var peer = TestServerPeer.CreateForCurrentTransport();
      var address = peer.Address;
      using var timeout = new CancellationTokenSource(CallTimeout);
      var token = timeout.Token;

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
      await using var peer = TestServerPeer.CreateForCurrentTransport();
      var address = peer.Address;
      using var timeout = new CancellationTokenSource(CallTimeout);
      var token = timeout.Token;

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
}
