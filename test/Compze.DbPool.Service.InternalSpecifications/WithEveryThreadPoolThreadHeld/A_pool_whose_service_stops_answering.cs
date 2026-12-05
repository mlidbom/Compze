using System.Diagnostics;
using Compze.DbPool.Service.InternalSpecifications.AsAChildProcess;
using Compze.DbPool.Service.InternalSpecifications.Network;
using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Service.InternalSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>A pool whose process has found its DbPool service, which runs as a child process, through a proxy that then stops answering, as a<br/>
/// service that hangs: connections to it are made, and wait unanswered. A new pool's first reservation, made with every thread-pool thread<br/>
/// held, ends once the service has given no answer for the 45 seconds a pool waits for one, saying that the service is unreachable: the<br/>
/// socket's own receive timeout ends the wait, which needs no thread-pool thread to fire.</summary>
public class A_pool_whose_service_stops_answering : DbPoolServiceSpecification
{
   static readonly TimeSpan PatienceForAnAnswer = TimeSpan.FromSeconds(45);

   ServiceAsAChildProcess? _service;
   AProxyInFrontOfTheService? _proxy;

   public A_pool_whose_service_stops_answering() => RunsInOneDIContainersRunAlone();

   ///<summary>Starts the service as a child process only, as <see cref="A_pool_reserving_from_a_service_in_another_process"/> does: a<br/>
   /// service of this process's own would serve on the pool the specification holds, and on Linux, where this process's socket completions<br/>
   /// run inline, MySqlConnector deadlocks a service in it.</summary>
   protected override async Task InitializeAsyncInternal()
   {
      _service = await ServiceAsAChildProcess.StartAsync(PoolName, Instance.ConfigurationFileOwningOnlyThis());
      _proxy = new AProxyInFrontOfTheService(_service.Address);
      PointThePoolsAt(_proxy.Address);
      await NewPool().ConnectionStringForAsync("reserved as the process finds the service");
      await _proxy.StopsAnsweringAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _proxy?.AnswersAgain();
      await ReturnThePoolsAsync();
      if(_proxy != null) await _proxy.DisposeAsync();
      if(_service != null) await _service.DisposeAsync();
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
