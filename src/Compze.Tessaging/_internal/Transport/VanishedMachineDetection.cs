using System.Net.Sockets;

namespace Compze.Tessaging._internal.Transport;

///<summary>How a transport that connects over TCP notices that the machine at the other end has vanished: it was paused,<br/>
/// turned off or cut off from the network, so nothing answers and nothing closes the connection either. Within seconds,<br/>
/// rather than when the call's deadline runs out, five minutes by default.<br/>
/// Compze.Hosting's registry across machines notices that its registry server's machine has vanished the same way, which<br/>
/// is why this is shared with that library.</summary>
///<remarks>A connect that nothing answers is given up after <see cref="PatienceForTheConnect"/>. The operating system would<br/>
/// wait far longer: about 21 seconds on Windows, and over two minutes on Linux.<br/>
/// A connection whose peer machine vanished while it was open is ended by TCP keepalive (<see cref="TurnKeepaliveOn"/>).<br/>
/// Nothing arrives on such a connection, and a request that awaits its response would otherwise wait for its deadline.</remarks>
///<remarks>With keepalive the operating system probes a connection that has been silent for<br/>
/// <see cref="SecondsOfSilenceBeforeTheFirstProbe"/> seconds, one probe every <see cref="SecondsBetweenProbes"/> second, and<br/>
/// fails the connection, and whatever reads from it, once <see cref="UnansweredProbesBeforeTheConnectionFails"/> probes in a row<br/>
/// went unanswered. A peer that is busy handling a request answers the probes: its operating system answers them, not its<br/>
/// handler. So keepalive can't be specified on one machine, where the operating system at both ends is the same one, and<br/>
/// answers.</remarks>
static class VanishedMachineDetection
{
   internal static readonly TimeSpan PatienceForTheConnect = TimeSpan.FromSeconds(5);

   const int SecondsOfSilenceBeforeTheFirstProbe = 5;
   const int SecondsBetweenProbes = 1;
   const int UnansweredProbesBeforeTheConnectionFails = 5;

   ///<summary>Has the operating system probe <paramref name="connectedSocket"/>'s connection whenever it falls silent, and<br/>
   /// fail it when the probes go unanswered.</summary>
   internal static void TurnKeepaliveOn(Socket connectedSocket)
   {
      connectedSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
      connectedSocket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, SecondsOfSilenceBeforeTheFirstProbe);
      connectedSocket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, SecondsBetweenProbes);
      connectedSocket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, UnansweredProbesBeforeTheConnectionFails);
   }
}
