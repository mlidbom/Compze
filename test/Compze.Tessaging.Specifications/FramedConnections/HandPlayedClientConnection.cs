using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>One connection of a client that a specification plays by hand, to an endpoint of the current test's<br/>
/// framed-connection transport: a pipe or a TCP socket on which only what the specification writes is said.<br/>
/// It stays open until the specification disposes it, whatever the client it plays would have done.</summary>
sealed class HandPlayedClientConnection : IAsyncDisposable
{
   ///<summary>The connection itself, for a specification that writes or reads bytes of its own.</summary>
   internal Stream Stream { get; }

   HandPlayedClientConnection(Stream stream) => Stream = stream;

   ///<summary>Opens a connection to the endpoint listening at <paramref name="address"/>, with nothing said on it yet.</summary>
   internal static async Task<HandPlayedClientConnection> OpenToAsync(EndpointAddress address, CancellationToken token) =>
      new(FramedConnectionWire.IsSpokenOverANamedPipeInTheCurrentTest ? await ConnectPipeAsync(address, token) : await ConnectSocketAsync(address, token));

   ///<summary>Says the preface, and that this is connection <paramref name="connectionNumber"/> of<br/>
   /// <paramref name="clientInstance"/>. It does not wait for what the endpoint answers.</summary>
   internal async Task IntroduceAsync(Guid clientInstance, ulong connectionNumber, CancellationToken token)
   {
      await Stream.WriteAsync(FramedConnectionWire.Preface, token);
      await Stream.WriteAsync(FramedConnectionWire.Introduction(clientInstance, connectionNumber), token);
   }

   ///<summary>Reads the preface that the endpoint answers the connection with, and nothing after it.</summary>
   internal async Task<byte[]> ReadPrefaceAsync(CancellationToken token)
   {
      var preface = new byte[FramedConnectionWire.Preface.Length];
      await Stream.ReadExactlyAsync(preface, token);
      return preface;
   }

   ///<summary>Reads the endpoint's acceptance of the connection: its preface, and the window it offers.</summary>
   internal async Task ReadAcceptanceAsync(CancellationToken token)
   {
      var preface = FramedConnectionWire.Preface;
      var acceptance = new byte[preface.Length + sizeof(ushort)];
      await Stream.ReadExactlyAsync(acceptance, token);
      acceptance.Take(preface.Length).Must().SequenceEqual(preface);
      BinaryPrimitives.ReadUInt16LittleEndian(acceptance.AsSpan(preface.Length)).Must().Be(FramedConnectionWire.Window);
   }

   ///<summary><see cref="IntroduceAsync"/>, then <see cref="ReadAcceptanceAsync"/>: after it the endpoint reads requests<br/>
   /// from this connection.</summary>
   internal async Task IntroduceAndBeAcceptedAsync(Guid clientInstance, ulong connectionNumber, CancellationToken token)
   {
      await IntroduceAsync(clientInstance, connectionNumber, token);
      await ReadAcceptanceAsync(token);
   }

   internal Task WriteFrameAsync(byte kind, byte code, ulong exchangeId, Action<BinaryWriter> extensionsAndPayload, CancellationToken token) =>
      FramedConnectionWire.WriteFrameAsync(Stream, kind, code, exchangeId, extensionsAndPayload, token);

   ///<summary>Reads the endpoint's next response, and answers the id of the exchange it ends and the outcome it reports.</summary>
   internal Task<(ulong Id, byte Outcome)> ReadOutcomeAsync(CancellationToken token) => FramedConnectionWire.ReadOutcomeAsync(Stream, token);

   ///<summary>Waits until the endpoint has closed the connection, and answers how many bytes the endpoint said on it<br/>
   /// first, from where the specification stopped reading.</summary>
   internal async Task<int> BytesReadUntilTheEndpointClosedItAsync(CancellationToken token)
   {
      var bytesRead = 0;
      var buffer = new byte[256];
      try
      {
         while(await Stream.ReadAsync(buffer, token) is var count and not 0) bytesRead += count;
      }
      catch(IOException) {} //A connection the endpoint closed with bytes of ours unread ends in an error, not in an orderly end of stream.
      return bytesRead;
   }

   public ValueTask DisposeAsync() => Stream.DisposeAsync();

   static async Task<Stream> ConnectSocketAsync(EndpointAddress address, CancellationToken token)
   {
#pragma warning disable CA2000 // The stream returned owns the socket and closes it when disposed, and the catch closes a socket that never connected: an ownership the analyzer cannot follow into NetworkStream.
      var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
#pragma warning restore CA2000
      try
      {
         await socket.ConnectAsync(IPAddress.Parse(address.Uri.Host), address.Uri.Port, token);
         return new NetworkStream(socket, ownsSocket: true);
      }
      catch
      {
         socket.Dispose();
         throw;
      }
   }

   static async Task<Stream> ConnectPipeAsync(EndpointAddress address, CancellationToken token)
   {
      var pipe = new NamedPipeClientStream(".", address.Uri.AbsolutePath.Trim('/'), PipeDirection.InOut, PipeOptions.Asynchronous);
      try
      {
         await pipe.ConnectAsync(token);
         return pipe;
      }
      catch
      {
         await pipe.DisposeAsync();
         throw;
      }
   }
}
