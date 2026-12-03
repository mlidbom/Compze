using System.Net;
using System.Net.Sockets;
using Compze.Hosting.AcrossMachines;
using Compze.Tests.Infrastructure;
using Compze.xUnitBDD;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.AcrossMachines;

///<summary>An <see cref="EndpointRegistryServer"/> is disposed at the moment it starts to wait for a participant to<br/>
/// connect: when it has just started listening, or has just accepted a participant.</summary>
///<remarks>On Windows .NET fails a wait that is cancelled at that moment with a <see cref="SocketException"/> saying the<br/>
/// operation was aborted, where a wait that is cancelled later ends in an <see cref="OperationCanceledException"/>.<br/>
/// Before the server took that for its own stop, disposing it threw the <see cref="SocketException"/>.</remarks>
///<remarks>The moment is a few instructions long, and nothing a specification can reach says when it is. So servers are<br/>
/// started and disposed thousands of times, with the disposal a little later each time. That is no proof: against the<br/>
/// server as it was, about half of the runs of this specification failed.</remarks>
public class When_a_registry_server_is_disposed_as_it_starts_to_wait_for_a_participant : UniversalTestBase
{
   const int ServersStartedAtOnce = 4;
   const int TimesEachIsStartedAndDisposed = 1500;
   const int LatestDisposalInSpins = 20_000;
   const int SpinsLaterEachTime = 100;

   [XF] public async Task every_disposal_completes_without_an_exception() =>
      await Task.WhenAll(Enumerable.Range(0, ServersStartedAtOnce).Select(_ => Task.Run(StartAndDisposeAServerManyTimesAsync)));

   static async Task StartAndDisposeAServerManyTimesAsync()
   {
      for(var time = 0; time < TimesEachIsStartedAndDisposed; time++)
      {
         var server = EndpointRegistryServer.StartListeningAt(new IPEndPoint(IPAddress.Loopback, port: 0));
         Thread.SpinWait(time * SpinsLaterEachTime % LatestDisposalInSpins);
         await server.DisposeAsync();
      }
   }
}
