using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tests.Infrastructure.Net;

namespace Compze.Tessaging.Specifications.BestEffort;

sealed class FramedDeliveryRelay : DeliveryRelay
{
   readonly TcpListener? _tcp;
   readonly string? _pipe;
   readonly Task _listening;
   internal override EndpointAddress Address { get; }

   internal FramedDeliveryRelay(EndpointAddress destination) : base(destination)
   {
      if(FramedConnectionWire.UsesNamedPipes)
      {
         _pipe = TestTransportProtocol.CreateUniquePipeName();
         Address = new(new Uri($"compze.pipe://localhost/{_pipe}"));
      }
      else
      {
         _tcp = EphemeralPortTcpListener.StartOnLoopback();
         Address = new(new Uri($"compze.tcp://{_tcp.LocalEndpoint}"));
      }
      _listening = ListenAsync();
   }

   async Task ListenAsync()
   {
      var connections = new List<Task>();
      try
      {
         while(!Stopping.IsCancellationRequested)
         {
            var client = await AcceptConnectionUntilStoppedAsync(Stopping);
            if(client == null) return;
            connections.Add(ForwardAsync(client, Stopping));
         }
      }
      finally { await Task.WhenAll(connections); }
   }

   async Task<Stream?> AcceptConnectionUntilStoppedAsync(CancellationToken stopping)
   {
      if(_tcp != null)
      {
         Socket socket;
         try { socket = await _tcp.AcceptSocketAsync(stopping); }
#pragma warning disable CA1031 // Disposal ends the accept, whatever the socket throws as it stops accepting.
         catch(Exception) when(stopping.IsCancellationRequested) { return null; }
#pragma warning restore CA1031
         return new NetworkStream(socket, ownsSocket: true);
      }

      var pipe = new NamedPipeServerStream(_pipe!, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
      try { await pipe.WaitForConnectionAsync(stopping); return pipe; }
#pragma warning disable CA1031 // Disposal ends the wait, whatever the pipe throws as it stops waiting.
      catch(Exception) when(stopping.IsCancellationRequested) { await pipe.DisposeAsync(); return null; }
#pragma warning restore CA1031
      catch { await pipe.DisposeAsync(); throw; }
   }

   async Task ForwardAsync(Stream client, CancellationToken relayStopping)
   {
      await using var ownedClient = client;
      var connectionsEnding = ConnectionsEnding;
      using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(relayStopping, connectionsEnding);
      var ending = linkedCancellation.Token;
      try
      {
         if(await AwaitEndOfBlockedConnectionAsync(relayStopping)) return;
         var destination = Destination.Uri;
         if(_tcp != null)
         {
            using var tcp = new TcpClient();
            try { await tcp.ConnectAsync(IPAddress.Loopback, destination.Port, ending); }
#pragma warning disable CA1031 // Disposal ends the relay's pending connect, regardless of the socket exception.
            catch(Exception) when(IsEnding()) { return; }
#pragma warning restore CA1031
            await ForwardExchangesAsync(tcp.GetStream());
         }
         else
         {
            await using var pipe = new NamedPipeClientStream(".", destination.AbsolutePath.Trim('/'), PipeDirection.InOut, PipeOptions.Asynchronous);
            try { await pipe.ConnectAsync(ending); }
#pragma warning disable CA1031 // Disposal ends the relay's pending connect, regardless of the pipe exception.
            catch(Exception) when(IsEnding()) { return; }
#pragma warning restore CA1031
            await ForwardExchangesAsync(pipe);
         }
      }
      catch(IOException) {} //One end closed its connection, or its process is gone. TCP reports a reset when bytes were still unread.
      catch(OperationCanceledException) when(IsEnding()) {}

      //Asks the tokens themselves: what is cancelled with them can end before the token linked to them has been cancelled.
      bool IsEnding() => relayStopping.IsCancellationRequested || connectionsEnding.IsCancellationRequested;

      async Task ForwardExchangesAsync(Stream server)
      {
         await ForwardBytesAsync(client, server, FramedConnectionWire.Preface.Length + FramedConnectionWire.IntroductionLength, ending);
         var serverPreface = await ForwardBytesAsync(server, client, FramedConnectionWire.Preface.Length, ending);
         if(serverPreface[^1] != TestTransportProtocol.Version) return; //An endpoint of another protocol version says no more.
         await ForwardBytesAsync(server, client, sizeof(ushort), ending);
         while(true)
         {
            var request = await ReadFrameAsync(client, ending);
            var kind = GetExchangeKind(request);
            if(kind == Exchange.ExactlyOnceTessages && request[sizeof(int)] == FramedConnectionWire.RequestFrame)
               foreach(var delivery in ReadExactlyOnceDeliveries(request)) Forwarding(delivery);
            if(await DropAsync(kind, At.Request, ending)) return;
            await server.WriteAsync(request, ending);
            if(request[sizeof(int)] != FramedConnectionWire.RequestFrame) continue;
            var reply = await ReadFrameAsync(server, ending);
            if(await DropAsync(kind, At.Reply, ending)) return;
            if(ServeLegacyAdvertisement && kind == Exchange.Advertisement && reply[5] == FramedConnectionWire.Success)
               reply = CreateLegacyAdvertisementReply(reply);
            await client.WriteAsync(reply, ending);
         }
      }
   }

   ///<summary>Reads the exactly-once deliveries in <paramref name="request"/>. After the frame's header and its empty<br/>
   /// extension block come their sender and their count, then for each the tessage's id, its type's id and name and its body, each<br/>
   /// a length and UTF-8, then its sequence number and its declared predecessor.</summary>
   static IReadOnlyList<ExactlyOnceDelivery> ReadExactlyOnceDeliveries(byte[] request)
   {
      using var reader = new BinaryReader(new MemoryStream(request, sizeof(int) + 2 + sizeof(ulong) + sizeof(ushort), request.Length - (sizeof(int) + 2 + sizeof(ulong) + sizeof(ushort))), Encoding.UTF8);
      ReadString(); //Their sender.
      var count = reader.ReadInt32();
      var deliveries = new List<ExactlyOnceDelivery>(count);
      for(var index = 0; index < count; index++) deliveries.Add(ReadOne());
      return deliveries;

      ExactlyOnceDelivery ReadOne()
      {
         var tessageId = Guid.Parse(ReadString());
         for(var field = 0; field < 3; field++) ReadString(); //Its type's id and name, and its body.
         return new ExactlyOnceDelivery(tessageId, sequenceNumber: reader.ReadInt64(), declaredPredecessor: reader.ReadInt64());
      }

      string ReadString() => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
   }

   static Exchange GetExchangeKind(byte[] frame) => frame[sizeof(int) + 1] switch
   {
      1 => Exchange.ExactlyOnceTessages,
      7 => Exchange.BestEffortTevent,
      6 => DiscoveryQuery(Encoding.UTF8.GetString(frame)),
      _ => Exchange.Other
   };

   byte[] CreateLegacyAdvertisementReply(byte[] response)
   {
      // The response header is followed by the empty extension block, then the length-prefixed UTF-8 payload.
      var exchangeId = BinaryPrimitives.ReadUInt64LittleEndian(response.AsSpan(sizeof(int) + 2));
      const int payloadStart = sizeof(int) + 2 + sizeof(ulong) + sizeof(ushort) + sizeof(int);
      var legacy = LegacyAdvertisement(Encoding.UTF8.GetString(response, payloadStart, response.Length - payloadStart));
      return FramedConnectionWire.EncodeFrame(2, FramedConnectionWire.Success, exchangeId, writer =>
      {
         writer.Write((ushort)0);
         FramedConnectionWire.WriteString(writer, legacy);
      });
   }

   static async Task<byte[]> ForwardBytesAsync(Stream from, Stream to, int count, CancellationToken token)
   {
      var bytes = new byte[count];
      await from.ReadExactlyAsync(bytes, token);
      await to.WriteAsync(bytes, token);
      return bytes;
   }

   static async Task<byte[]> ReadFrameAsync(Stream from, CancellationToken token)
   {
      var length = new byte[sizeof(int)];
      await from.ReadExactlyAsync(length, token);
      var frame = new byte[sizeof(int) + BinaryPrimitives.ReadInt32LittleEndian(length)];
      length.CopyTo(frame, 0);
      await from.ReadExactlyAsync(frame.AsMemory(sizeof(int)), token);
      return frame;
   }

   protected override async Task StopListeningAsync()
   {
      try { await _listening; }
      finally { _tcp?.Dispose(); }
   }
}
