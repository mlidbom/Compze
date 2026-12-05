using System.Net.NetworkInformation;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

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

   IReadOnlyList<string> ConnectionsToTheServiceWaitingOutTheirClose() =>
   [
      ..IPGlobalProperties.GetIPGlobalProperties()
                          .GetActiveTcpConnections()
                          .Where(it => it.State == TcpState.TimeWait && (it.LocalEndPoint.Port == ServiceAddress.Port || it.RemoteEndPoint.Port == ServiceAddress.Port))
                          .Select(it => $"{it.LocalEndPoint} to {it.RemoteEndPoint}")
   ];
}
