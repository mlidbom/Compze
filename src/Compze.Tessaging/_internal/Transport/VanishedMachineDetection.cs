using System.Net.Sockets;

namespace Compze.Tessaging._internal.Transport;

///<summary>Detects an unreachable TCP peer before the remote call deadline expires. Used by both the transport<br/>
/// and the network registry.</summary>
///<remarks><see cref="ConnectionTimeout"/> limits connection establishment. For established connections,<br/>
/// <see cref="EnableKeepalive"/> starts probes after <see cref="KeepaliveIdleSeconds"/> seconds of inactivity.<br/>
/// The OS sends probes every <see cref="KeepaliveIntervalSeconds"/> second and fails the connection after<br/>
/// <see cref="KeepaliveRetryCount"/> consecutive probes without a response. The peer's OS responds independently<br/>
/// of the handler, so a busy handler does not cause a disconnect.</remarks>
static class VanishedMachineDetection
{
   internal static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(5);

   const int KeepaliveIdleSeconds = 5;
   const int KeepaliveIntervalSeconds = 1;
   const int KeepaliveRetryCount = 5;

   ///<summary>Has the operating system probe <paramref name="connectedSocket"/>'s connection whenever it falls silent, and<br/>
   /// fail it if the probes receive no response.</summary>
   internal static void EnableKeepalive(Socket connectedSocket)
   {
      connectedSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
      connectedSocket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, KeepaliveIdleSeconds);
      connectedSocket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, KeepaliveIntervalSeconds);
      connectedSocket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, KeepaliveRetryCount);
   }
}
