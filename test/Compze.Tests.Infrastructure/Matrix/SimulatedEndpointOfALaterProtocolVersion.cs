using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using Compze.Threading.Tasks;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure.Net;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>An endpoint of the transport protocol's next version, as far as a client of an earlier version can come to know<br/>
/// one: it listens at an address of the current test's transport, and tells a client which version it speaks in the way<br/>
/// that every version of the protocol does on that transport. Nothing of it is the transport's own code.</summary>
public abstract class SimulatedEndpointOfALaterProtocolVersion : IAsyncDisposable
{
   ///<summary>The version of the protocol that it speaks: one that no released Compze speaks yet.</summary>
   public const byte VersionItSpeaks = TheTransportProtocol.Version + 1;

   int _timesAClientConnected;

   public static SimulatedEndpointOfALaterProtocolVersion OnTheCurrentTestsTransport() => TestEnv.Transport switch
   {
      Transport.NamedPipes => new OnANamedPipe(),
      Transport.Tcp        => new OnTcp(),
      _                    => throw new NotSupportedException($"No endpoint of a later version is simulated for {TestEnv.Transport}.")
   };

   ///<summary>Where it listens: what a client is told to connect to.</summary>
   public abstract EndpointAddress Address { get; }

   ///<summary>How many times a client has connected to it.</summary>
   public int TimesAClientConnected => Volatile.Read(ref _timesAClientConnected);

   public abstract ValueTask DisposeAsync();

   void NoteThatAClientConnected() => Interlocked.Increment(ref _timesAClientConnected);

   ///<summary>A pipe named as every version names its pipes, <c>Compze.v&lt;version&gt;.</c> and what makes the name unique.<br/>
   /// The name is all that it tells a client: it answers nothing on the pipe.</summary>
   sealed class OnANamedPipe : SimulatedEndpointOfALaterProtocolVersion
   {
      readonly string _pipeName = $"Compze.v{VersionItSpeaks}.{Guid.NewGuid():N}";
      readonly NamedPipeServerStream _pipe;
      readonly CancellationTokenSource _disposing = new();
      readonly Task _waitingForAClient;

      internal OnANamedPipe()
      {
         _pipe = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
         _waitingForAClient = Task.Run(NoteAClientThatConnectsAsync);
      }

      public override EndpointAddress Address => new(new Uri($"compze.pipe://localhost/{_pipeName}"));

      async Task NoteAClientThatConnectsAsync()
      {
         try
         {
            await _pipe.WaitForConnectionAsync(_disposing.Token).caf();
         }
#pragma warning disable CA1031 // Disposal ends the wait, whatever the pipe throws as it stops waiting.
         catch(Exception) when(_disposing.IsCancellationRequested) { return; }
#pragma warning restore CA1031
         NoteThatAClientConnected();
      }

      public override async ValueTask DisposeAsync()
      {
         await _disposing.CancelAsync().caf();
         await _waitingForAClient.caf();
         await _pipe.DisposeAsync().caf();
         _disposing.Dispose();
      }
   }

   ///<summary>Listens on the loopback address, and answers each client that connects, one at a time.</summary>
   abstract class ListeningOnASocket : SimulatedEndpointOfALaterProtocolVersion
   {
      readonly TcpListener _listener = EphemeralPortTcpListener.StartOnLoopback();
      readonly CancellationTokenSource _disposing = new();
      readonly Task _answeringClients;

      protected ListeningOnASocket() => _answeringClients = Task.Run(AnswerEachClientThatConnectsAsync);

      protected IPEndPoint ListensAt => (IPEndPoint)_listener.LocalEndpoint;

      ///<summary>Says on <paramref name="connection"/> what an endpoint of the later version says to a client of an<br/>
      /// earlier one. The connection is closed after it.</summary>
      protected abstract Task AnswerAsync(Stream connection, CancellationToken token);

      async Task AnswerEachClientThatConnectsAsync()
      {
         while(true)
         {
            Socket client;
            try { client = await _listener.AcceptSocketAsync(_disposing.Token).caf(); }
#pragma warning disable CA1031 // Disposal ends the accept, whatever the socket throws as it stops accepting.
            catch(Exception) when(_disposing.IsCancellationRequested) { return; }
#pragma warning restore CA1031

            await using var connection = new NetworkStream(client, ownsSocket: true);
            NoteThatAClientConnected();
            try
            {
               await AnswerAsync(connection, _disposing.Token).caf();
               await ReadUntilTheClientClosesTheConnectionAsync(connection, _disposing.Token).caf();
            }
            catch(OperationCanceledException) when(_disposing.IsCancellationRequested) { return; }
         }
      }

      ///<summary>Closing the connection before the client has would reset it, which can discard what the client has not<br/>
      /// read of the answer yet.</summary>
      static async Task ReadUntilTheClientClosesTheConnectionAsync(Stream connection, CancellationToken token)
      {
         var whatTheClientStillSays = new byte[256];
         while(await connection.ReadAsync(whatTheClientStillSays, token).caf() != 0) {}
      }

      public override async ValueTask DisposeAsync()
      {
         await _disposing.CancelAsync().caf();
         await _answeringClients.caf();
         _listener.Dispose();
         _disposing.Dispose();
      }
   }

   ///<summary>Answers a client's preface with its own, <c>CPZE</c> and its version, as an endpoint of every version does,<br/>
   /// also to a client whose version it does not speak.</summary>
   sealed class OnTcp : ListeningOnASocket
   {
      const int LengthOfAPreface = 5;

      public override EndpointAddress Address => new(new Uri($"compze.tcp://{ListensAt}"));

      protected override async Task AnswerAsync(Stream connection, CancellationToken token)
      {
         await connection.ReadExactlyAsync(new byte[LengthOfAPreface], token).caf();
         await connection.WriteAsync(new[] { (byte)'C', (byte)'P', (byte)'Z', (byte)'E', VersionItSpeaks }, token).caf();
      }
   }
}
