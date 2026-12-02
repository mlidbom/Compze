using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.Typermedia;

public partial class When_a_remote_endpoint_serves_concurrent_calls
{
   ///<summary>A peer of the current test's framed-connection transport that a specification plays by hand: it listens at<br/>
   /// an address of its own, and says on the wire only what the specification writes to its <see cref="Connection"/>.</summary>
   abstract class HandPlayedPeer : IAsyncDisposable
   {
      internal static HandPlayedPeer OfTheCurrentTestsTransport() =>
         TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes ? new OnANamedPipe() : new OnTcp();

      ///<summary>Where the peer listens: what a client is told to connect to.</summary>
      internal abstract EndpointAddress Address { get; }

      ///<summary>Waits for the client's next connection, which is the peer's <see cref="Connection"/> from then on.</summary>
      internal abstract Task AcceptConnectionAsync(CancellationToken token);

      ///<summary>The connection accepted last.</summary>
      internal abstract Stream Connection { get; }

      ///<summary>Ends the connection without a word, as a peer whose process died does. The peer goes on listening.</summary>
      internal abstract void DropConnection();

      public abstract ValueTask DisposeAsync();

      ///<summary>One instance of a pipe: it is the listener and, once a client has connected, the connection.</summary>
      sealed class OnANamedPipe : HandPlayedPeer
      {
         readonly string _pipeName = $"Compze.v2.{Guid.NewGuid():N}";
         readonly NamedPipeServerStream _pipe;

         internal OnANamedPipe() => _pipe = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

         internal override EndpointAddress Address => new(new Uri($"compze.pipe://localhost/{_pipeName}"));
         internal override Task AcceptConnectionAsync(CancellationToken token) => _pipe.WaitForConnectionAsync(token);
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

         internal override async Task AcceptConnectionAsync(CancellationToken token) =>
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
}
