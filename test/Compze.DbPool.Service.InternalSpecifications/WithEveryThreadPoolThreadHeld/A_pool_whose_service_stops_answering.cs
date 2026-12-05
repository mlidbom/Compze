using System.Diagnostics;
using Compze.DbPool.Service.InternalSpecifications.Network;
using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Service.InternalSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>A pool whose process has found its DbPool service, through a proxy that then stops answering, as a service that hangs: connections<br/>
/// to it are made, and wait unanswered. A new pool's first reservation, made with every thread-pool thread held, ends once the service has<br/>
/// given no answer for the 45 seconds a pool waits for one, saying that the service is unreachable: the socket's own receive timeout ends<br/>
/// the wait, which needs no thread-pool thread to fire.</summary>
public class A_pool_whose_service_stops_answering : DbPoolServiceSpecification
{
   static readonly TimeSpan PatienceForAnAnswer = TimeSpan.FromSeconds(45);

   AProxyInFrontOfTheService _proxy = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _proxy = new AProxyInFrontOfTheService(ServiceAddress);
      PointThePoolsAt(_proxy.Address);
      await NewPool().ConnectionStringForAsync("reserved as the process finds the service");
      await _proxy.StopsAnsweringAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _proxy.AnswersAgain();
      await ReturnThePoolsAsync();
      await _proxy.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void a_new_pools_first_reservation_with_every_thread_pool_thread_held_ends_once_no_answer_came_for_45_seconds_saying_that_the_service_is_unreachable() =>
      HowTheReservationEnded().Must().Satisfy(it => it.Message.Contains("has been unreachable for", StringComparison.Ordinal)
                                                   && it.Message.Contains("gave no answer within 45 seconds", StringComparison.Ordinal)
                                                   && it.Took >= PatienceForAnAnswer - TimeSpan.FromMilliseconds(100)
                                                   && it.Took < PatienceForAnAnswer + TimeSpan.FromSeconds(5));

   ReservationEnded HowTheReservationEnded()
   {
      var pool = NewPool();
      var stopwatch = Stopwatch.StartNew();
      return EveryThreadPoolThreadHeld.Run(() =>
      {
         try
         {
            pool.ConnectionStringFor("reserved once the service stopped answering");
            return new ReservationEnded("It was given a database.", stopwatch.Elapsed);
         }
#pragma warning disable CA1031 // What the reservation threw is what the specification asserts on.
         catch(Exception thrown)
#pragma warning restore CA1031
         {
            return new ReservationEnded(thrown.Message, stopwatch.Elapsed);
         }
      }, PatienceForAnAnswer + TimeSpan.FromSeconds(30));
   }

   ///<summary>What the reservation ended with, and how long after it started.</summary>
   sealed class ReservationEnded
   {
      internal ReservationEnded(string message, TimeSpan took)
      {
         Message = message;
         Took = took;
      }

      public string Message { get; }
      public TimeSpan Took { get; }
   }
}
