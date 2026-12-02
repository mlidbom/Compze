using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using Compze.Tessaging.Endpoints.Discovery;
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
         await using var oldClient = await ConnectToTheEndpointAsync(patience.Token);
         await oldClient.WriteAsync(new byte[] { 6 }, patience.Token);
         try { (await oldClient.ReadAsync(new byte[1], patience.Token)).Must().Be(0); }
         catch(IOException) {} //The server closed on the legacy first byte.
      }
      else
      {
         using var http = new HttpClient();
         using var body = new StringContent("{}");
         using var response = await http.PostAsync(new Uri(_endpoint.Address!.Uri, "internal/endpoint-discovery/query"), body, patience.Token);
         response.StatusCode.Must().Be(HttpStatusCode.UpgradeRequired);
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
         await using(var first = await ConnectToTheEndpointAsync(token))
         {
            await IntroduceClientAsync(first, instance, connectionNumber: 1, token);
            for(var index = 0; index < names.Length; index++) await WriteTueryAsync(first, (ulong)index + 1, names[index]);
            await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(token);
         }

         await using var next = await ConnectToTheEndpointAsync(token);
         await IntroduceClientAsync(next, instance, connectionNumber: 2, token);
         await WriteTueryAsync(next, 1, "next");
         await WriteTueryAsync(next, 2, "cancel before execution");
         await WriteFrameAsync(next, 3, 0, 2, writer => writer.Write((ushort)0), token);
         (await ReadOutcomeAsync(next, token)).Must().Be((2UL, (byte)5));
         _server.Call("next").Entered.Task.IsCompleted.Must().BeFalse();
         _server.Call("cancel before execution").Entered.Task.IsCompleted.Must().BeFalse();

         _server.Call(names[0]).Release.TrySetResult();
         await _server.Call("next").Entered.Task.WaitAsync(token);
         _server.Call("next").Release.TrySetResult();
         (await ReadOutcomeAsync(next, token)).Must().Be((1UL, (byte)1));
      }
      finally { _server.ReleaseAll(); }

      Task WriteTueryAsync(Stream connection, ulong id, string name) =>
         WriteFrameAsync(connection, 1, 3, id, writer =>
         {
            writer.Write((ushort)8);
            writer.Write(DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeMilliseconds());
            WriteString(writer, Guid.NewGuid().ToString());
            WriteString(writer, typeId);
            WriteString(writer, nameof(GreetingTuery));
            WriteString(writer, JsonSerializer.Serialize(new GreetingTuery { Name = name }));
         }, token);
   }

   [PCT] public async Task a_call_waiting_for_capacity_moves_to_the_replacement_while_the_written_call_stays_unknown()
   {
      if(!TheTransportIsAFramedConnectionTransport) return;
      await using var peer = HandPlayedPeer.OfTheCurrentTestsTransport();
      var address = peer.Address;
      using var patience = new CancellationTokenSource(Patience);
      var token = patience.Token;

      var written = _client.ConnectAsync(address);
      await AcceptExchangesAsync(peer, window: 1, token);
      await ReadRequestIdAsync(peer.Connection, token);
      var waiting = _client.ConnectAsync(address);
      waiting.IsCompleted.Must().BeFalse();
      peer.DropConnection();
      await InvokingAsync(() => written.WaitAsync(token)).Must().ThrowAsync<TessageOutcomeUnknownException>();

      await AcceptExchangesAsync(peer, window: 1, token);
      var replacementId = await ReadRequestIdAsync(peer.Connection, token);
      await WriteFrameAsync(peer.Connection, 2, 3, replacementId, writer => writer.Write((ushort)0), token);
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
      await ReadIntroductionAsync(peer, token);
      var second = _client.ConnectAsync(address);
      peer.DropConnection();
      await AcceptExchangesAsync(peer, window: 2, token);

      var firstId = await ReadRequestIdAsync(peer.Connection, token);
      var secondId = await ReadRequestIdAsync(peer.Connection, token);
      (firstId != secondId).Must().BeTrue();
      await WriteFrameAsync(peer.Connection, 2, 3, secondId, writer => writer.Write((ushort)0), token);
      await WriteFrameAsync(peer.Connection, 2, 3, firstId, writer => writer.Write((ushort)0), token);
      await InvokingAsync(() => first.WaitAsync(token)).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
      await InvokingAsync(() => second.WaitAsync(token)).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
   }

   static async Task ReadIntroductionAsync(HandPlayedPeer peer, CancellationToken token)
   {
      await peer.AcceptConnectionAsync(token);
      await peer.Connection.ReadExactlyAsync(new byte[Preface.Length + 16 + sizeof(ulong)], token);
   }

   static async Task AcceptExchangesAsync(HandPlayedPeer peer, ushort window, CancellationToken token)
   {
      await ReadIntroductionAsync(peer, token);
      var accepted = new byte[Preface.Length + sizeof(ushort)];
      Preface.CopyTo(accepted, 0);
      BinaryPrimitives.WriteUInt16LittleEndian(accepted.AsSpan(Preface.Length), window);
      await peer.Connection.WriteAsync(accepted, token);
   }

   static async Task<ulong> ReadRequestIdAsync(Stream peer, CancellationToken token)
   {
      var size = new byte[4];
      await peer.ReadExactlyAsync(size, token);
      var frame = new byte[BinaryPrimitives.ReadInt32LittleEndian(size)];
      await peer.ReadExactlyAsync(frame, token);
      frame[0].Must().Be((byte)1);
      return BinaryPrimitives.ReadUInt64LittleEndian(frame.AsSpan(2));
   }

   ///<summary>What either side of a connection says first: <c>CPZE</c> and the version of the wire.</summary>
   static readonly byte[] Preface = [(byte)'C', (byte)'P', (byte)'Z', (byte)'E', 3];

   ///<summary>The transports that speak the version 3 wire over a connection of their own: named pipes and TCP.</summary>
   static bool TheTransportIsAFramedConnectionTransport =>
      TestEnv.Transport is Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes or Compze.Tests.Infrastructure.Matrix.Transport.Tcp;

   ///<summary>A connection to the endpoint's address with nothing said on it yet, as its transport's client opens it: a pipe or a TCP socket.</summary>
   async Task<Stream> ConnectToTheEndpointAsync(CancellationToken token)
   {
      if(TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes) return await ConnectPipeAsync(token);
      return await ConnectSocketAsync(token);
   }

   async Task<Stream> ConnectSocketAsync(CancellationToken token)
   {
      var address = _endpoint.Address!.Uri;
#pragma warning disable CA2000 // The stream returned owns the socket and closes it when disposed, and the catch closes a socket that never connected: an ownership the analyzer cannot follow into NetworkStream.
      var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
#pragma warning restore CA2000
      try
      {
         await socket.ConnectAsync(IPAddress.Parse(address.Host), address.Port, token);
         return new NetworkStream(socket, ownsSocket: true);
      }
      catch
      {
         socket.Dispose();
         throw;
      }
   }

   async Task<Stream> ConnectPipeAsync(CancellationToken token)
   {
      var stream = new NamedPipeClientStream(".", _endpoint.Address!.Uri.AbsolutePath.Trim('/'), PipeDirection.InOut, PipeOptions.Asynchronous);
      try
      {
         await stream.ConnectAsync(token);
         return stream;
      }
      catch
      {
         await stream.DisposeAsync();
         throw;
      }
   }

   static async Task IntroduceClientAsync(Stream stream, Guid instance, ulong connectionNumber, CancellationToken token)
   {
      var number = new byte[sizeof(ulong)];
      BinaryPrimitives.WriteUInt64LittleEndian(number, connectionNumber);
      await stream.WriteAsync(Preface, token);
      await stream.WriteAsync(instance.ToByteArray(bigEndian: true), token);
      await stream.WriteAsync(number, token);
      var answer = new byte[Preface.Length + sizeof(ushort)];
      await stream.ReadExactlyAsync(answer, token);
      answer.Take(Preface.Length).Must().SequenceEqual(Preface);
      BinaryPrimitives.ReadUInt16LittleEndian(answer.AsSpan(Preface.Length)).Must().Be((ushort)64);
   }

   static async Task WriteFrameAsync(Stream stream, byte kind, byte code, ulong id, Action<BinaryWriter> payload, CancellationToken token)
   {
      using var frame = new MemoryStream();
      using var writer = new BinaryWriter(frame, Encoding.UTF8, leaveOpen: true);
      writer.Write(0);
      writer.Write(kind);
      writer.Write(code);
      writer.Write(id);
      payload(writer);
      BinaryPrimitives.WriteInt32LittleEndian(frame.GetBuffer(), checked((int)frame.Length - 4));
      await stream.WriteAsync(frame.GetBuffer().AsMemory(0, (int)frame.Length), token);
   }

   static void WriteString(BinaryWriter writer, string value)
   {
      var bytes = Encoding.UTF8.GetBytes(value);
      writer.Write(bytes.Length);
      writer.Write(bytes);
   }

   static async Task<(ulong Id, byte Outcome)> ReadOutcomeAsync(Stream stream, CancellationToken token)
   {
      var size = new byte[4];
      await stream.ReadExactlyAsync(size, token);
      var frame = new byte[BinaryPrimitives.ReadInt32LittleEndian(size)];
      await stream.ReadExactlyAsync(frame, token);
      frame[0].Must().Be((byte)2);
      return (BinaryPrimitives.ReadUInt64LittleEndian(frame.AsSpan(2)), frame[1]);
   }
}
