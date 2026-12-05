using System.Net.NetworkInformation;
using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Lending;

///<summary>Each request to the service is a connection of its own. One that waits out its close keeps the client's port for minutes, so a<br/>
/// client making requests faster than its ports come back, some 130 a second from one machine, would find its connects failing: the lending<br/>
/// times program's pools did so against the service on their own machine.</summary>
public class Pools_reserving_and_returning_one_after_another : DbPoolServiceSpecification
{
   const int Pools = 50;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      for(var round = 0; round < Pools; round++)
      {
         await NewPool().ConnectionStringForAsync("reserved and returned");
         await ReturnThePoolsAsync();
      }
   }

   [PCT] public void leave_no_connection_to_the_service_waiting_out_its_close() => ConnectionsToTheServiceWaitingOutTheirClose().Must().BeEmpty();

   IReadOnlyList<string> ConnectionsToTheServiceWaitingOutTheirClose()
   {
      var machine = IPGlobalProperties.GetIPGlobalProperties();
      var portsOtherServersListenAt = machine.GetActiveTcpListeners().Select(it => it.Port).Where(it => it != ServiceAddress.Port).ToHashSet();
      return
      [
         ..machine.GetActiveTcpConnections()
                  .Where(it => it.State == TcpState.TimeWait && IsAConnectionToTheService(it, portsOtherServersListenAt))
                  .Select(it => $"{it.LocalEndPoint} to {it.RemoteEndPoint}")
      ];
   }

   ///<summary>Whether <paramref name="connection"/> was one to the specification's service: its end at the service, or a client's end, which<br/>
   /// connected to the service. Not another server's end of a connection whose client's port happens to be the one the specification's<br/>
   /// service listens at, such as a DbPool service installed on this machine, at 7531, which was closed while the port was a client's.</summary>
   bool IsAConnectionToTheService(TcpConnectionInformation connection, IReadOnlySet<int> portsOtherServersListenAt) =>
      connection.LocalEndPoint.Equals(ServiceAddress)
      || connection.RemoteEndPoint.Equals(ServiceAddress) && !portsOtherServersListenAt.Contains(connection.LocalEndPoint.Port);
}
