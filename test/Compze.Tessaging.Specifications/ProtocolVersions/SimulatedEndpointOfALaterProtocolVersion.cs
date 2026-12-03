using System.Globalization;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.ProtocolVersions;

///<summary>An endpoint of version 4 of the transport protocol, as far as a client of an earlier version can come to know<br/>
/// one: it listens at an address of the current test's transport, and tells a client which version it speaks in the way<br/>
/// that every version of the protocol does on that transport. Nothing of it is the transport's own code.</summary>
abstract class SimulatedEndpointOfALaterProtocolVersion : IAsyncDisposable
{
   ///<summary>The version of the protocol that it speaks: one that no released Compze speaks yet.</summary>
   internal const byte VersionItSpeaks = 4;

   int _timesAClientConnected;

   internal static SimulatedEndpointOfALaterProtocolVersion OnTheCurrentTestsTransport() => TestEnv.Transport switch
   {
      Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes => new OnANamedPipe(),
      Compze.Tests.Infrastructure.Matrix.Transport.Tcp        => new OnTcp(),
      Compze.Tests.Infrastructure.Matrix.Transport.AspNetCore => new OverHttp(),
      _                                                       => throw new NotSupportedException($"No endpoint of a later version is simulated for {TestEnv.Transport}.")
   };

   ///<summary>Where it listens: what a client is told to connect to.</summary>
   internal abstract EndpointAddress Address { get; }

   ///<summary>How many times a client has connected to it.</summary>
   internal int TimesAClientConnected => Volatile.Read(ref _timesAClientConnected);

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

      internal override EndpointAddress Address => new(new Uri($"compze.pipe://localhost/{_pipeName}"));

      async Task NoteAClientThatConnectsAsync()
      {
         try
         {
            await _pipe.WaitForConnectionAsync(_disposing.Token);
            NoteThatAClientConnected();
         }
         catch(OperationCanceledException) when(_disposing.IsCancellationRequested) {} //Disposed before any client connected.
      }

      public override async ValueTask DisposeAsync()
      {
         await _disposing.CancelAsync();
         await _waitingForAClient;
         await _pipe.DisposeAsync();
         _disposing.Dispose();
      }
   }

   ///<summary>Listens on the loopback address, and answers each client that connects, one at a time.</summary>
   abstract class ListeningOnASocket : SimulatedEndpointOfALaterProtocolVersion
   {
      readonly TcpListener _listener = new(IPAddress.Loopback, port: 0);
      readonly CancellationTokenSource _disposing = new();
      readonly Task _answeringClients;

      protected ListeningOnASocket()
      {
         _listener.Start();
         _answeringClients = Task.Run(AnswerEachClientThatConnectsAsync);
      }

      protected IPEndPoint ListensAt => (IPEndPoint)_listener.LocalEndpoint;

      ///<summary>Says on <paramref name="connection"/> what an endpoint of the later version says to a client of an<br/>
      /// earlier one. The connection is closed after it.</summary>
      protected abstract Task AnswerAsync(Stream connection, CancellationToken token);

      async Task AnswerEachClientThatConnectsAsync()
      {
         try
         {
            while(true)
            {
               await using var connection = new NetworkStream(await _listener.AcceptSocketAsync(_disposing.Token), ownsSocket: true);
               NoteThatAClientConnected();
               await AnswerAsync(connection, _disposing.Token);
               await ReadUntilTheClientClosesTheConnectionAsync(connection, _disposing.Token);
            }
         }
         catch(OperationCanceledException) when(_disposing.IsCancellationRequested) {} //Disposed: the wait for the next client was cancelled.
         catch(SocketException) when(_disposing.IsCancellationRequested) {} //Disposed, as above: Windows fails an accept that is cancelled as it starts with a socket error.
      }

      ///<summary>Closing the connection before the client has would reset it, which can discard what the client has not<br/>
      /// read of the answer yet.</summary>
      static async Task ReadUntilTheClientClosesTheConnectionAsync(Stream connection, CancellationToken token)
      {
         var whatTheClientStillSays = new byte[256];
         while(await connection.ReadAsync(whatTheClientStillSays, token) != 0) {}
      }

      public override async ValueTask DisposeAsync()
      {
         await _disposing.CancelAsync();
         await _answeringClients;
         _listener.Dispose();
         _disposing.Dispose();
      }
   }

   ///<summary>Answers a client's preface with its own, <c>CPZE</c> and its version, as an endpoint of every version does,<br/>
   /// also to a client whose version it does not speak.</summary>
   sealed class OnTcp : ListeningOnASocket
   {
      const int LengthOfAPreface = 5;

      internal override EndpointAddress Address => new(new Uri($"compze.tcp://{ListensAt}"));

      protected override async Task AnswerAsync(Stream connection, CancellationToken token)
      {
         await connection.ReadExactlyAsync(new byte[LengthOfAPreface], token);
         await connection.WriteAsync(new[] { (byte)'C', (byte)'P', (byte)'Z', (byte)'E', VersionItSpeaks }, token);
      }
   }

   ///<summary>Answers every HTTP request with 426, Upgrade Required, and its version in the header <c>Compze-Protocol</c>,<br/>
   /// as an endpoint of every version answers a request on a route of a version it does not speak.</summary>
   sealed class OverHttp : ListeningOnASocket
   {
      internal override EndpointAddress Address => new(new Uri($"http://{ListensAt}/"));

      protected override async Task AnswerAsync(Stream connection, CancellationToken token)
      {
         await ReadARequestAsync(connection, token);
         await connection.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 426 Upgrade Required\r\nCompze-Protocol: {VersionItSpeaks}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), token);
      }

      ///<summary>Reads the request's headers and its body, whose length the header <c>Content-Length</c> tells.</summary>
      static async Task ReadARequestAsync(Stream connection, CancellationToken token)
      {
         using var reader = new StreamReader(connection, Encoding.ASCII, leaveOpen: true);
         var lengthOfTheBody = 0;
         while(await reader.ReadLineAsync(token) is { Length: > 0 } header)
         {
            const string contentLength = "Content-Length:";
            if(header.StartsWith(contentLength, StringComparison.OrdinalIgnoreCase))
               lengthOfTheBody = int.Parse(header[contentLength.Length..], CultureInfo.InvariantCulture);
         }
         //Read as ASCII, a body is as many characters as it is bytes.
         await reader.ReadBlockAsync(new char[lengthOfTheBody], token);
      }
   }
}
