using System.Net;
using System.Net.Sockets;
using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.Threading;
using Compze.DbPool.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Service.InternalSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>A client resets connections to the service while the service, in this process, accepts none: every thread-pool thread is held,<br/>
/// so its loop that accepts connections can't go on, and the connections wait in its listening socket's queue, where a client that gives up<br/>
/// on its request resets them. On Windows, accepting such a connection fails. The service goes on accepting the connections after it: a<br/>
/// reservation made once the pool is free again is answered. The service owns no SQL instance, so the answer is a refusal, which it gives<br/>
/// only to a connection it accepted.</summary>
public class A_service_whose_client_resets_connections_before_it_accepts_them : DbPoolServiceSpecification
{
   IPEndPoint _service = null!;

   ///<summary>Starts a service that owns no instance, and nothing else: a service owning this engine's instance, in a process whose socket<br/>
   /// completions run inline, as this one's do on Linux in CI, deadlocks in MySqlConnector.</summary>
   protected override async Task InitializeAsyncInternal()
   {
      _service = await StartAServiceOwningNoInstanceAsync();
      PointThePoolsAt(_service);
   }

   [PCT] public void a_reservation_made_once_the_thread_pool_is_free_again_is_answered_with_the_refusal_of_a_service_owning_no_instance() =>
      HowAReservationEndsAfterTheResets().Must().StartWith("The DbPool service refused: The DbPool service owns no");

   string HowAReservationEndsAfterTheResets()
   {
      EveryThreadPoolThreadHeld.Run(() =>
      {
         for(var connection = 0; connection < 3; connection++) ResetAConnectionTo(_service);
      });
      try
      {
         NewPool().ConnectionStringFor("reserved after the resets");
         return "It was given a database.";
      }
#pragma warning disable CA1031 // What the reservation threw is what the specification asserts on.
      catch(Exception ended)
#pragma warning restore CA1031
      {
         return ended.Message;
      }
   }

   ///<summary>Connects to <paramref name="service"/> and resets the connection at once, as a client does that gives up on its request.</summary>
   static void ResetAConnectionTo(IPEndPoint service)
   {
      using var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
      socket.LingerState = new LingerOption(enable: true, seconds: 0);
      socket.Connect(service);
   }
}
