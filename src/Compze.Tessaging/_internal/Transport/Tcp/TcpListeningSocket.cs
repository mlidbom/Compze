using System.Net;
using System.Net.Sockets;
using Compze.Internals.Logging;

namespace Compze.Tessaging._internal.Transport.Tcp;

///<summary>Starts listening for TCP connections: binds a new socket to an IP address and port of this machine, and has it<br/>
/// listen. The TCP transport's servers start listening so, and so does Compze.Hosting's registry server, which is why this is<br/>
/// shared with that library.</summary>
///<remarks>Binding to port 0 requests a free port. On some Windows machines, such as those that run<br/>
/// Hyper-V, Windows fails about one such bind in 16,000 with <see cref="SocketError.NoBufferSpaceAvailable"/> (WSAENOBUFS,<br/>
/// 10055), as if the ports had run out, while thousands are free. So such a bind is retried once, which almost surely<br/>
/// succeeds. Without that, the start of an endpoint or a registry server would fail about as often. A real shortage of ports<br/>
/// fails the second bind too, and the start fails with that failure.</remarks>
///<remarks>The cause is a defect in Windows' flow steering engine (<c>fse.sys</c>), when its port tracker is on, as it is<br/>
/// with Hyper-V. When Windows picks the free port at random and picks 65535, the number wraps to 0. The port tracker rejects<br/>
/// port 0, and the bind fails. The next random pick almost surely isn't 65535.</remarks>
static class TcpListeningSocket
{
   ///<summary>Returns a socket that listens at <paramref name="listenAddress"/>, which the caller owns. Port 0 in<br/>
   /// <paramref name="listenAddress"/> has the operating system pick a free port, which the socket's<br/>
   /// <see cref="Socket.LocalEndPoint"/> then reports.</summary>
   ///<exception cref="SocketException">Binding or listening failed, such as when the port is in use.</exception>
   internal static Socket StartListening(IPEndPoint listenAddress)
   {
      var socket = BindWithPortTrackerRetry(listenAddress);
      try
      {
         socket.Listen();
         return socket;
      }
      catch //Resource cleanup, not handling: no caller came to own the socket, so nothing else will close it.
      {
         socket.Dispose();
         throw;
      }
   }

   static Socket BindWithPortTrackerRetry(IPEndPoint address)
   {
      try
      {
         return CreateBoundSocket(address);
      }
      catch(SocketException bindFailure) when(IsPossibleWindowsPortTrackerFailure(bindFailure))
      {
         //hack: Windows' port tracker (fse.sys, on with Hyper-V) fails a bind to port 0 whose random pick is 65535, which wraps
         //   to 0, with WSAENOBUFS. See windows-port-tracker-fails-a-random-port in dev_docs/hacks-and-fragile-ways.md, and
         //   topic 11e2ab9ec1e248e89d998b015f8566a4.
         CompzeLogger.For(typeof(TcpListeningSocket)).Info($"Windows failed a bind to a free port of {address.Address} with WSAENOBUFS, which its port tracker's defect does about once in 16,000 such binds. Binding once more.");
         return CreateBoundSocket(address);
      }

      bool IsPossibleWindowsPortTrackerFailure(SocketException bindFailure) =>
         address.Port == 0 && bindFailure.SocketErrorCode == SocketError.NoBufferSpaceAvailable;
   }

   static Socket CreateBoundSocket(IPEndPoint address)
   {
      var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      try
      {
         socket.Bind(address);
         return socket;
      }
      catch //Resource cleanup, not handling: no caller came to own the socket, so nothing else will close it.
      {
         socket.Dispose();
         throw;
      }
   }
}
