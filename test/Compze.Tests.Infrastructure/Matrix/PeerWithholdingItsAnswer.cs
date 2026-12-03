using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>A peer at an address of the current test's transport that accepts one connection and reads the request on it,<br/>
/// but never answers: such as an endpoint that hangs. What a caller does while it waits for the answer, such as giving up the<br/>
/// wait, is what a specification observes.</summary>
public sealed class PeerWithholdingItsAnswer : IAsyncDisposable
{
   readonly NamedPipeServerStream? _pipe;
   readonly TcpListener? _listener;
   TcpClient? _connection;

   ///<summary>Where the peer listens, in the form an endpoint registry announces and a client connects to.</summary>
   public EndpointAddress Address { get; }

   PeerWithholdingItsAnswer(NamedPipeServerStream? pipe, TcpListener? listener, EndpointAddress address)
   {
      _pipe = pipe;
      _listener = listener;
      Address = address;
   }

   ///<summary>Starts listening at an address of the current test's transport: a named pipe, or a port on the loopback address.</summary>
   public static PeerWithholdingItsAnswer ListeningOnTheCurrentTestsTransport()
   {
      if(TestEnv.Transport == Transport.NamedPipes)
      {
         var pipeName = $"Compze.v3.{Guid.NewGuid():N}";
         return new PeerWithholdingItsAnswer(new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous),
                                             null,
                                             new EndpointAddress(new Uri($"compze.pipe://localhost/{pipeName}")));
      }

      var listener = new TcpListener(IPAddress.Loopback, 0);
      listener.Start();
      var scheme = TestEnv.Transport == Transport.Tcp ? "compze.tcp" : "http";
      return new PeerWithholdingItsAnswer(null, listener, new EndpointAddress(new Uri($"{scheme}://{listener.LocalEndpoint}/")));
   }

   ///<summary>Completes once a caller has connected and the first byte of its request has arrived: from then on the caller<br/>
   /// waits for an answer that never comes.</summary>
   public async Task AwaitARequestAsync(CancellationToken cancellationToken)
   {
      Stream stream;
      if(_pipe != null)
      {
         await _pipe.WaitForConnectionAsync(cancellationToken).caf();
         stream = _pipe;
      }
      else
      {
         _connection = await _listener!.AcceptTcpClientAsync(cancellationToken).caf();
         stream = _connection.GetStream();
      }

      await stream.ReadExactlyAsync(new byte[1], cancellationToken).caf();
   }

   public async ValueTask DisposeAsync()
   {
      _connection?.Dispose();
      _listener?.Dispose();
      if(_pipe != null) await _pipe.DisposeAsync().caf();
   }
}
