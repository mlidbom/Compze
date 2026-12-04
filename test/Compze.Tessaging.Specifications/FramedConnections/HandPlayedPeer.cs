using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>A peer of the current test's framed-connection transport that a specification plays by hand: it listens at<br/>
/// an address of its own, and says on the wire only what the specification writes to its <see cref="Connection"/>.</summary>
abstract class HandPlayedPeer : IAsyncDisposable
{
   internal static HandPlayedPeer OfTheCurrentTestsTransport() =>
      FramedConnectionWire.IsSpokenOverANamedPipeInTheCurrentTest ? new OnANamedPipe() : new OnTcp();

   ///<summary>Where the peer listens: what a client is told to connect to.</summary>
   internal abstract EndpointAddress Address { get; }

   ///<summary>Waits for the client's next connection, which is the peer's <see cref="Connection"/> from then on.</summary>
   protected abstract Task AcceptConnectionAsync(CancellationToken token);

   ///<summary>The connection accepted last.</summary>
   internal abstract Stream Connection { get; }

   ///<summary>Ends the connection without a word, as a peer whose process died does. The peer goes on listening.</summary>
   internal abstract void DropConnection();

   public abstract ValueTask DisposeAsync();

   ///<summary>Waits for the client's next connection and reads what the client says first on it, its preface and its<br/>
   /// introduction, and answers nothing: the client goes on waiting for the peer's acceptance.</summary>
   internal async Task AcceptConnectionAndReadIntroductionAsync(CancellationToken token)
   {
      await AcceptConnectionAsync(token);
      await Connection.ReadExactlyAsync(new byte[FramedConnectionWire.Preface.Length + FramedConnectionWire.IntroductionLength], token);
   }

   ///<summary><see cref="AcceptConnectionAndReadIntroductionAsync"/>, then accepts the connection on the wire, offering<br/>
   /// a window of <paramref name="window"/> outstanding requests: the client sends its requests from then on.</summary>
   internal async Task AcceptExchangesAsync(ushort window, CancellationToken token)
   {
      await AcceptConnectionAndReadIntroductionAsync(token);
      var preface = FramedConnectionWire.Preface;
      var acceptance = new byte[preface.Length + sizeof(ushort)];
      preface.CopyTo(acceptance, 0);
      BinaryPrimitives.WriteUInt16LittleEndian(acceptance.AsSpan(preface.Length), window);
      await Connection.WriteAsync(acceptance, token);
   }

   ///<summary>Reads the client's next request frame, and answers the id of the exchange it begins.</summary>
   internal Task<ulong> ReadRequestIdAsync(CancellationToken token) => FramedConnectionWire.ReadRequestIdAsync(Connection, token);

   internal Task WriteFrameAsync(byte kind, byte code, ulong exchangeId, Action<BinaryWriter> extensionsAndPayload, CancellationToken token) =>
      FramedConnectionWire.WriteFrameAsync(Connection, kind, code, exchangeId, extensionsAndPayload, token);

   ///<summary>One instance of a pipe: it is the listener and, once a client has connected, the connection.</summary>
   sealed class OnANamedPipe : HandPlayedPeer
   {
      readonly string _pipeName = $"Compze.v4.{Guid.NewGuid():N}";
      readonly NamedPipeServerStream _pipe;

      internal OnANamedPipe() => _pipe = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

      internal override EndpointAddress Address => new(new Uri($"compze.pipe://localhost/{_pipeName}"));
      protected override Task AcceptConnectionAsync(CancellationToken token) => _pipe.WaitForConnectionAsync(token);
      internal override Stream Connection => _pipe;
      internal override void DropConnection() => _pipe.Disconnect();
      public override ValueTask DisposeAsync() => _pipe.DisposeAsync();
   }

   ///<summary>A socket listening on the loopback address, and the connection it accepted last.</summary>
   sealed class OnTcp : HandPlayedPeer
   {
      readonly TcpListener _listener = new(IPAddress.Loopback, port: 0);
      NetworkStream? _connection;

      internal OnTcp() => _listener.Start();

      internal override EndpointAddress Address => new(new Uri($"compze.tcp://{_listener.LocalEndpoint}"));

      protected override async Task AcceptConnectionAsync(CancellationToken token) =>
         _connection = new NetworkStream(await _listener.AcceptSocketAsync(token), ownsSocket: true);

      internal override Stream Connection => _connection ?? throw new InvalidOperationException("The peer has accepted no connection.");
      internal override void DropConnection() => Connection.Dispose();

      public override async ValueTask DisposeAsync()
      {
         if(_connection != null) await _connection.DisposeAsync();
         _listener.Dispose();
      }
   }
}
