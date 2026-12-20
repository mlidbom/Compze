using System.IO.Pipes;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The named-pipe transport's <see cref="IConnectionOpener"/>: connects a pipe to the server listening at a<br/>
/// <see cref="NamedPipeAddress"/>. The pipe is created <see cref="PipeOptions.CurrentUserOnly"/>, so it only connects to a<br/>
/// server running as the same user.</summary>
///<remarks>It looks for the pipe before each wait to connect, and throws a <see cref="NoServerAtTheAddressException"/><br/>
/// when there is none: a server publishes its address only once its pipe exists, so a missing pipe is a server that is<br/>
/// gone. While the pipe exists it goes on trying to connect, in short waits, until it is cancelled.</remarks>
///<remarks>A pipe's name says which version of the protocol its server speaks. To a pipe of another version it does<br/>
/// not connect: it throws an <see cref="ProtocolVersionMismatchException"/>, whether the pipe exists or not.</remarks>
///<remarks>The pipe is read and written with blocking calls only (see <see cref="IConnectionOpener"/>), which takes a different<br/>
/// pipe on each kind of system. On Windows, an <see cref="OverlappedPipeStream"/>. Elsewhere .NET's pipes are Unix domain<br/>
/// sockets, so the pipe is created without <see cref="PipeOptions.Asynchronous"/> and never used asynchronously, which leaves<br/>
/// its socket blocking; disposing it ends a blocking read or write, as for a TCP socket.</remarks>
sealed class NamedPipeConnectionOpener : IConnectionOpener
{
   const int ConnectionAttemptTimeoutMilliseconds = 250;

   public Stream OpenConnection(EndpointAddress address, CancellationToken cancellationToken)
   {
      var pipeName = NamedPipeAddress.GetPipeName(address);
      if(NamedPipeAddress.FindServerProtocolVersion(pipeName) is {} serverProtocolVersion && serverProtocolVersion != ExchangeFraming.Version)
         throw new ProtocolVersionMismatchException(localProtocolVersion: ExchangeFraming.Version, endpointProtocolVersion: serverProtocolVersion);

      var options = OperatingSystem.IsWindows() ? PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly : PipeOptions.CurrentUserOnly;
      var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, options);
      try
      {
         while(true)
         {
            if(!NamedPipeAddress.Exists(pipeName)) throw new NoServerAtTheAddressException($"No version {ExchangeFraming.Version} pipe at {address}.");
            try
            {
               pipe.Connect(ConnectionAttemptTimeoutMilliseconds);
               return OperatingSystem.IsWindows() ? new OverlappedPipeStream(pipe) : pipe;
            }
            catch(TimeoutException) { cancellationToken.ThrowIfCancellationRequested(); }
         }
      }
      catch //Resource cleanup, not handling: the pipe was never returned to the caller, so nothing else will dispose it.
      {
         pipe.Dispose();
         throw;
      }
   }
}
