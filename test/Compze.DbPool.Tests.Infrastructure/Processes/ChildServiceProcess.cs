using System.Diagnostics;

namespace Compze.DbPool.Tests.Infrastructure.Processes;

///<summary>A service a specification starts in a separate process, such as a DbPool service, endpoint host or registry server.</summary>
public static class ChildServiceProcess
{
   ///<summary>Starts the service with the runtime's default socket completions. A Linux specification that holds its client's thread-pool workers
   /// can enable inline completions for that client. In the service, a driver's synchronous socket read on the socket event thread can
   /// wait for the very thread performing the read. This occurred in MySqlConnector during shutdown.</summary>
   ///<remarks>In Linux CI run 47288628887 the child stopped in <c>MySqlConnector.ServerSession.FinishQuerying</c>, reading from<br/>
   /// <see cref="System.Net.Security.SslStream"/> on the socket event loop that had to complete the read.</remarks>
   public static Process Start(ProcessStartInfo startInfo)
   {
      // The measurements and the scope of the client's switch are in dev_docs/synchronous-database-sockets-on-linux.md.
      startInfo.Environment.Remove("DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS");
      return Process.Start(startInfo)!;
   }
}
