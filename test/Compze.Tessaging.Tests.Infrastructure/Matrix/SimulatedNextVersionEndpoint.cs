using Compze.Tests.Infrastructure.Matrix;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using Compze.Threading.Tasks;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure.Net;

namespace Compze.Tessaging.Tests.Infrastructure.Matrix;

///<summary>Simulates a peer using the next transport protocol version. It reports its version<br/>
/// over the active matrix transport independently of the production transport implementation.</summary>
public abstract class SimulatedNextVersionEndpoint : IAsyncDisposable
{
   ///<summary>The version of the protocol that it speaks: one that no released Compze speaks yet.</summary>
   public const byte ProtocolVersion = TestTransportProtocol.Version + 1;

   int _connectionCount;

   public static SimulatedNextVersionEndpoint CreateForMatrixTransport() => TestEnv.Transport switch
   {
      MatrixTransport.NamedPipes => new NamedPipeEndpoint(),
      MatrixTransport.Tcp        => new TcpEndpoint(),
      _                    => throw new NotSupportedException($"No endpoint of a later version is simulated for {TestEnv.Transport}.")
   };

   ///<summary>The address clients connect to.</summary>
   public abstract EndpointAddress Address { get; }

   ///<summary>How many times a client has connected to it.</summary>
   public int ConnectionCount => Volatile.Read(ref _connectionCount);

   public abstract ValueTask DisposeAsync();

   void RecordConnection() => Interlocked.Increment(ref _connectionCount);

   ///<summary>A pipe named as every version names its pipes, <c>Compze.v&lt;version&gt;.</c> and what makes the name unique.<br/>
   /// The client learns the protocol version from the pipe name alone. No response is sent.</summary>
   sealed class NamedPipeEndpoint : SimulatedNextVersionEndpoint
   {
      readonly string _pipeName = $"Compze.v{ProtocolVersion}.{Guid.NewGuid():N}";
      readonly NamedPipeServerStream _pipe;
      readonly CancellationTokenSource _disposing = new();
      readonly Task _connectionTask;

      internal NamedPipeEndpoint()
      {
         _pipe = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
         _connectionTask = Task.Run(AwaitAndRecordConnectionAsync);
      }

      public override EndpointAddress Address => new(new Uri($"compze.pipe://localhost/{_pipeName}"));

      async Task AwaitAndRecordConnectionAsync()
      {
         try
         {
            await _pipe.WaitForConnectionAsync(_disposing.Token).caf();
         }
#pragma warning disable CA1031 // Disposal ends the wait, whatever the pipe throws as it stops waiting.
         catch(Exception) when(_disposing.IsCancellationRequested) { return; }
#pragma warning restore CA1031
         RecordConnection();
      }

      public override async ValueTask DisposeAsync()
      {
         await _disposing.CancelAsync().caf();
         await _connectionTask.caf();
         await _pipe.DisposeAsync().caf();
         _disposing.Dispose();
      }
   }

   ///<summary>Listens on the loopback address, and responds to each client that connects, one at a time.</summary>
   abstract class SocketEndpoint : SimulatedNextVersionEndpoint
   {
      readonly TcpListener _listener = EphemeralPortTcpListener.StartOnLoopback();
      readonly CancellationTokenSource _disposing = new();
      readonly Task _clientLoop;

      protected SocketEndpoint() => _clientLoop = Task.Run(ServeClientsAsync);

      protected IPEndPoint ListenAddress => (IPEndPoint)_listener.LocalEndpoint;

      ///<summary>Says on <paramref name="connection"/> what an endpoint of the later version says to a client of an<br/>
      /// earlier one. The connection is closed after it.</summary>
      protected abstract Task RespondAsync(Stream connection, CancellationToken token);

      async Task ServeClientsAsync()
      {
         while(true)
         {
            Socket client;
            try { client = await _listener.AcceptSocketAsync(_disposing.Token).caf(); }
#pragma warning disable CA1031 // Disposal ends the accept, whatever the socket throws as it stops accepting.
            catch(Exception) when(_disposing.IsCancellationRequested) { return; }
#pragma warning restore CA1031

            await using var connection = new NetworkStream(client, ownsSocket: true);
            RecordConnection();
            try
            {
               await RespondAsync(connection, _disposing.Token).caf();
               await ReadUntilDisconnectAsync(connection, _disposing.Token).caf();
            }
            catch(OperationCanceledException) when(_disposing.IsCancellationRequested) { return; }
         }
      }

      ///<summary>Closing the connection before the client has would reset it, which can discard what the client has not<br/>
      /// read of the response yet.</summary>
      static async Task ReadUntilDisconnectAsync(Stream connection, CancellationToken token)
      {
         var receiveBuffer = new byte[256];
         while(await connection.ReadAsync(receiveBuffer, token).caf() != 0) {}
      }

      public override async ValueTask DisposeAsync()
      {
         await _disposing.CancelAsync().caf();
         await _clientLoop.caf();
         _listener.Dispose();
         _disposing.Dispose();
      }
   }

   ///<summary>Responds to a client's preface with its own, <c>CPZE</c> and its version, as an endpoint of every version does,<br/>
   /// also to a client whose version it does not speak.</summary>
   sealed class TcpEndpoint : SocketEndpoint
   {
      const int PrefaceLength = 5;

      public override EndpointAddress Address => new(new Uri($"compze.tcp://{ListenAddress}"));

      protected override async Task RespondAsync(Stream connection, CancellationToken token)
      {
         await connection.ReadExactlyAsync(new byte[PrefaceLength], token).caf();
         await connection.WriteAsync(new[] { (byte)'C', (byte)'P', (byte)'Z', (byte)'E', ProtocolVersion }, token).caf();
      }
   }
}
