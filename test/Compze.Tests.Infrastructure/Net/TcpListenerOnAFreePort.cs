using System.Net;
using System.Net.Sockets;

namespace Compze.Tests.Infrastructure.Net;

///<summary>Starts a <see cref="TcpListener"/> on the loopback address, at a port the operating system picks: what a<br/>
/// specification's stand-in for an endpoint or a peer listens with.</summary>
///<remarks>When Windows fails the bind with <see cref="SocketError.NoBufferSpaceAvailable"/> (WSAENOBUFS, 10055), it binds<br/>
/// once more. On some Windows machines, such as those that run Hyper-V, Windows fails about one bind to a free port in<br/>
/// 16,000 so, while thousands of ports are free, and a specification would fail as often.</remarks>
///<remarks>Compze's own listeners retry the same way through <c>TcpListeningSocket</c> in Compze.Tessaging, the production<br/>
/// one, whose documentation says what in Windows fails the bind. This is a second copy of that retry because the type is<br/>
/// internal, and specification projects can't reach Compze's internals.</remarks>
public static class TcpListenerOnAFreePort
{
   ///<summary>Returns a listener that listens on the loopback address, at the port its <see cref="TcpListener.LocalEndpoint"/><br/>
   /// tells. The caller owns it.</summary>
   public static TcpListener StartOnLoopback()
   {
      try
      {
         return StartedOnce();
      }
      catch(SocketException bindFailure) when(bindFailure.SocketErrorCode == SocketError.NoBufferSpaceAvailable)
      {
         //hack: Windows' port tracker fails a bind to port 0 whose random pick is 65535 with WSAENOBUFS. See
         //   windows-port-tracker-fails-a-random-port in dev_docs/hacks-and-fragile-ways.md.
         return StartedOnce();
      }

      static TcpListener StartedOnce()
      {
         var listener = new TcpListener(IPAddress.Loopback, port: 0);
         try
         {
            listener.Start();
            return listener;
         }
         catch //Resource cleanup, not handling: a listener whose bind failed still holds its socket, and no caller came to own it.
         {
            listener.Dispose();
            throw;
         }
      }
   }
}
