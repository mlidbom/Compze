using Compze.DbPool.Sqlite;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Logging;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.xUnitBDD;

namespace Compze.DbPool.Tests.Logging;

///<summary>A pool's log level is its own: setting one pool's level leaves the other pools in the process logging as they were set to.</summary>
///<remarks>The log backend is the process's, so other specifications running meanwhile write to it too: only the lines written on this<br/>
/// specification's thread count, as each reservation logs on the thread that makes it. On one SQL layer and one container, not on every<br/>
/// component combination: the log level is the pool's own, whatever it runs on.</remarks>
public class Two_pools_in_one_process_the_first_set_to_log_from_info_and_the_second_after_it_to_log_only_warnings : UniversalTestBase
{
   const string ReservationsLogLine = "Reserved pool database";

   readonly IDependencyInjectionContainer _containerOfTheFirstPool = ContainerWithAPool();
   readonly IDependencyInjectionContainer _containerOfTheSecondPool = ContainerWithAPool();
   readonly ILogBackend _theBackendBefore = CompzeLogger.Backend;
   readonly BackendCountingTheReservationsLoggedOnThisThread _backend = new(Environment.CurrentManagedThreadId);
   readonly int _reservationsLoggedByTheFirstPool;
   readonly int _reservationsLoggedByTheSecondPool;

   public Two_pools_in_one_process_the_first_set_to_log_from_info_and_the_second_after_it_to_log_only_warnings()
   {
      var firstPool = _containerOfTheFirstPool.Resolve<DbPool>();
      var secondPool = _containerOfTheSecondPool.Resolve<DbPool>();
      firstPool.SetLogLevel(LogLevel.Info);
      secondPool.SetLogLevel(LogLevel.Warning);
      CompzeLogger.Backend = _backend;

      firstPool.ConnectionStringFor("reserved by the first pool");
      _reservationsLoggedByTheFirstPool = _backend.ReservationsLogged;
      secondPool.ConnectionStringFor("reserved by the second pool");
      _reservationsLoggedByTheSecondPool = _backend.ReservationsLogged - _reservationsLoggedByTheFirstPool;
   }

   [XF] public void the_first_pool_logs_its_reservation() => _reservationsLoggedByTheFirstPool.Must().Be(1);
   [XF] public void the_second_pool_logs_no_reservation() => _reservationsLoggedByTheSecondPool.Must().Be(0);

   protected override async Task DisposeAsyncInternal()
   {
      CompzeLogger.Backend = _theBackendBefore;
      await _containerOfTheFirstPool.DisposeAsync();
      await _containerOfTheSecondPool.DisposeAsync();
   }

   static IDependencyInjectionContainer ContainerWithAPool() =>
      DIContainer.Microsoft.CreateTestingContainerBuilder()
                 ._mutate(it => it.Registrar.DbPool().SqliteMemoryDbPoolSqlLayer())
                 .Build();

   ///<summary>Counts the reservations logged on one thread, and passes every line on to the backend that was the process's before.</summary>
   sealed class BackendCountingTheReservationsLoggedOnThisThread : ILogBackend
   {
      readonly ILogBackend _theBackendBefore = CompzeLogger.Backend;
      readonly int _threadId;
      int _reservationsLogged;

      internal BackendCountingTheReservationsLoggedOnThisThread(int threadId) => _threadId = threadId;

      public int ReservationsLogged => Volatile.Read(ref _reservationsLogged);

      public void Write(LogLine line)
      {
         if(Environment.CurrentManagedThreadId == _threadId && line.RenderedMessage().StartsWith(ReservationsLogLine, StringComparison.Ordinal))
            Interlocked.Increment(ref _reservationsLogged);
         _theBackendBefore.Write(line);
      }
   }
}
