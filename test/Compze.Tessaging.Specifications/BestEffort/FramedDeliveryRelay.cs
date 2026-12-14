using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tests.Infrastructure.Net;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.BestEffort;

sealed class FramedDeliveryRelay : DeliveryRelay
{
   readonly TcpListener? _tcp;
   readonly string? _pipe;
   readonly Task _listening;
   internal override EndpointAddress Address { get; }

   internal FramedDeliveryRelay(EndpointAddress destination) : base(destination)
   {
      if(FramedConnectionWire.IsSpokenOverANamedPipeInTheCurrentTest)
      {
         _pipe = TheTransportProtocol.AUniquePipeName();
         Address = new(new Uri($"compze.pipe://localhost/{_pipe}"));
      }
      else
      {
         _tcp = TcpListenerOnAFreePort.StartOnLoopback();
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
            var client = await AcceptConnectionOrNullWhenStoppingAsync(Stopping);
            if(client == null) return;
            connections.Add(ForwardAsync(client, Stopping));
         }
      }
      finally { await Task.WhenAll(connections); }
   }

   async Task<Stream?> AcceptConnectionOrNullWhenStoppingAsync(CancellationToken stopping)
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

   async Task ForwardAsync(Stream client, CancellationToken stopping)
   {
      await using var ownedClient = client;
      try
      {
         var destination = Destination.Uri;
         if(_tcp != null)
         {
            using var tcp = new TcpClient();
            try { await tcp.ConnectAsync(IPAddress.Loopback, destination.Port, stopping); }
#pragma warning disable CA1031 // Disposal ends the relay's pending connect, regardless of the socket exception.
            catch(Exception) when(stopping.IsCancellationRequested) { return; }
#pragma warning restore CA1031
            await ForwardExchangesAsync(tcp.GetStream());
         }
         else
         {
            await using var pipe = new NamedPipeClientStream(".", destination.AbsolutePath.Trim('/'), PipeDirection.InOut, PipeOptions.Asynchronous);
            try { await pipe.ConnectAsync(stopping); }
#pragma warning disable CA1031 // Disposal ends the relay's pending connect, regardless of the pipe exception.
            catch(Exception) when(stopping.IsCancellationRequested) { return; }
#pragma warning restore CA1031
            await ForwardExchangesAsync(pipe);
         }
      }
      catch(EndOfStreamException) {}
      catch(IOException) when(stopping.IsCancellationRequested) {}
      catch(OperationCanceledException) when(stopping.IsCancellationRequested) {}

      async Task ForwardExchangesAsync(Stream server)
      {
         await ForwardBytesAsync(client, server, FramedConnectionWire.Preface.Length + FramedConnectionWire.IntroductionLength, stopping);
         await ForwardBytesAsync(server, client, FramedConnectionWire.Preface.Length + sizeof(ushort), stopping);
         while(true)
         {
            var request = await ReadFrameAsync(client, stopping);
            var kind = KindOf(request);
            if(kind is Exchange.ExactlyOnceTevent or Exchange.ExactlyOnceTommand && request[sizeof(int)] == FramedConnectionWire.RequestFrame)
               foreach(var delivery in ExactlyOnceDeliveriesIn(request)) Forwarding(delivery);
            if(await DropAsync(kind, At.Request, stopping)) return;
            await server.WriteAsync(request, stopping);
            if(request[sizeof(int)] != FramedConnectionWire.RequestFrame) continue;
            var reply = await ReadFrameAsync(server, stopping);
            if(await DropAsync(kind, At.Reply, stopping)) return;
            if(ServeLegacyAdvertisement && kind == Exchange.Advertisement && reply[5] == FramedConnectionWire.Success)
               reply = WithLegacyAdvertisement(reply);
            await client.WriteAsync(reply, stopping);
         }
      }
   }

   ///<summary>The exactly-once tessages' deliveries that <paramref name="request"/> asks for: after the frame's header and its empty<br/>
   /// extension block come, for each, the tessage's id, its type's id and name, its body and its sender, each a length and UTF-8,<br/>
   /// then its sequence number and its declared predecessor. A request of several has their count first, and each its kind.</summary>
   static IReadOnlyList<ExactlyOnceDelivery> ExactlyOnceDeliveriesIn(byte[] request)
   {
      using var reader = new BinaryReader(new MemoryStream(request, sizeof(int) + 2 + sizeof(ulong) + sizeof(ushort), request.Length - (sizeof(int) + 2 + sizeof(ulong) + sizeof(ushort))), Encoding.UTF8);
      //wip: the prototype of src/Compze.Tessaging/dev_docs/WIP/delivering-a-pairs-waiting-tessages-in-batches.md: kind 8 carries several.
      if(request[sizeof(int) + 1] != 8) return [ReadOne()];
      var count = reader.ReadInt32();
      return [..Enumerable.Range(0, count).Select(_ =>
      {
         reader.ReadByte(); //Its kind.
         return ReadOne();
      })];

      ExactlyOnceDelivery ReadOne()
      {
         var tessageId = Guid.Parse(ReadString());
         for(var field = 0; field < 4; field++) ReadString(); //Its type's id and name, its body, and its sender.
         return new ExactlyOnceDelivery(tessageId, sequenceNumber: reader.ReadInt64(), declaredPredecessor: reader.ReadInt64());
      }

      string ReadString() => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
   }

   static Exchange KindOf(byte[] frame) => frame[sizeof(int) + 1] switch
   {
      1 => Exchange.ExactlyOnceTevent,
      2 => Exchange.ExactlyOnceTommand,
      7 => Exchange.BestEffortTevent,
      6 => DiscoveryQuery(Encoding.UTF8.GetString(frame)),
      8 => KindOfTheFirstOfExactlyOnceTessages(frame),
      _ => Exchange.Other
   };

   ///<summary>A request carrying exactly-once tessages together is told by the kind of its first: the byte after the frame's<br/>
   /// header, its empty extension block and the tessages' count.</summary>
   //wip: the prototype of src/Compze.Tessaging/dev_docs/WIP/delivering-a-pairs-waiting-tessages-in-batches.md.
   static Exchange KindOfTheFirstOfExactlyOnceTessages(byte[] frame) => frame[sizeof(int) + 2 + sizeof(ulong) + sizeof(ushort) + sizeof(int)] switch
   {
      1 => Exchange.ExactlyOnceTevent,
      2 => Exchange.ExactlyOnceTommand,
      _ => Exchange.Other
   };

   byte[] WithLegacyAdvertisement(byte[] response)
   {
      // The response header is followed by the empty extension block, then the length-prefixed UTF-8 payload.
      var exchangeId = BinaryPrimitives.ReadUInt64LittleEndian(response.AsSpan(sizeof(int) + 2));
      const int payloadStart = sizeof(int) + 2 + sizeof(ulong) + sizeof(ushort) + sizeof(int);
      var legacy = LegacyAdvertisement(Encoding.UTF8.GetString(response, payloadStart, response.Length - payloadStart));
      return FramedConnectionWire.Frame(2, FramedConnectionWire.Success, exchangeId, writer =>
      {
         writer.Write((ushort)0);
         FramedConnectionWire.WriteString(writer, legacy);
      });
   }

   static async Task ForwardBytesAsync(Stream from, Stream to, int count, CancellationToken token)
   {
      var bytes = new byte[count];
      await from.ReadExactlyAsync(bytes, token);
      await to.WriteAsync(bytes, token);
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
