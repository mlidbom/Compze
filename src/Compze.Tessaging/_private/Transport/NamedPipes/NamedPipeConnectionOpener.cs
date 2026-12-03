using System.IO.Pipes;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The named-pipe transport's <see cref="IConnectionOpener"/>: connects a pipe to the server listening at a<br/>
/// <see cref="NamedPipeAddress"/>. The pipe is created <see cref="PipeOptions.CurrentUserOnly"/>, so it only connects to a<br/>
/// server running as the same user.</summary>
///<remarks>It looks for the pipe before each wait to connect, and throws a <see cref="NoServerAtTheAddressException"/><br/>
/// when there is none: a server publishes its address only once its pipe exists, so a missing pipe is a server that is<br/>
/// gone. While the pipe exists it goes on trying to connect, in short waits, until it is cancelled.</remarks>
///<remarks>A pipe's name says which version of the protocol its server speaks. To a pipe of another version it does<br/>
/// not connect: it throws an <see cref="EndpointSpeaksAnotherProtocolVersionException"/>, whether the pipe exists or not.</remarks>
sealed class NamedPipeConnectionOpener : IConnectionOpener
{
   const int MillisecondsToWaitForEachConnect = 250;

   public async Task<Stream> OpenConnectionAsync(EndpointAddress address, CancellationToken cancellationToken)
   {
      var pipeName = NamedPipeAddress.PipeNameFrom(address);
      if(NamedPipeAddress.VersionSpokenByTheServerOf(pipeName) is {} serversVersion && serversVersion != ExchangeFraming.Version)
         throw new EndpointSpeaksAnotherProtocolVersionException(thisProcessSpeaks: ExchangeFraming.Version, theEndpointSpeaks: serversVersion);

      var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
      try
      {
         while(true)
         {
            if(!NamedPipeAddress.Exists(pipeName)) throw new NoServerAtTheAddressException($"No version {ExchangeFraming.Version} pipe at {address}.");
            try
            {
               await pipe.ConnectAsync(MillisecondsToWaitForEachConnect, cancellationToken).caf();
               return pipe;
            }
            catch(TimeoutException) { cancellationToken.ThrowIfCancellationRequested(); }
         }
      }
      catch //Resource cleanup, not handling: the pipe was never handed to the caller, so nothing else will dispose it.
      {
         await pipe.DisposeAsync().caf();
         throw;
      }
   }
}
