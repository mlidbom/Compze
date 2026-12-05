using Compze.DbPool.Service.InternalSpecifications.AsAChildProcess;
using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Service.InternalSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>A pool of this process reserving from a DbPool service that runs as a child process, which serves it on its own pool: its<br/>
/// first reservation, the process's first from that service, made while every thread-pool thread of this process is held<br/>
/// (<see cref="EveryThreadPoolThreadHeld"/>), as a test's first <see cref="IDbPool.ConnectionStringFor"/> may be made while the other<br/>
/// tests keep every pool thread busy. Finding the service through its registry, connecting to it and reserving need no pool thread.</summary>
public class A_pool_reserving_from_a_service_in_another_process : DbPoolServiceSpecification
{
   ///<summary>Longer than <see cref="EveryThreadPoolThreadHeld.PatienceForACallThatNeedsNoPoolThread"/>: resetting a database takes seconds<br/>
   /// on a busy database server.</summary>
   static readonly TimeSpan PatienceForReservingAndResettingADatabase = TimeSpan.FromSeconds(30);

   ServiceAsAChildProcess _service = null!;

   ///<summary>Starts the service as a child process only: a service of this process's own would serve on the pool the specification holds.</summary>
   protected override async Task InitializeAsyncInternal()
   {
      _service = await ServiceAsAChildProcess.StartAsync(PoolName, Instance.ConfigurationFileOwningOnlyThis());
      PointThePoolsAt(_service.Address);
   }

   protected override async Task DisposeAsyncInternal()
   {
      await ReturnThePoolsAsync();
      await _service.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void its_first_reservation_with_every_thread_pool_thread_held_from_its_creation_on_is_given_a_database_of_the_services_pool() =>
      Instance.DatabaseNamed(EveryThreadPoolThreadHeld.Run(() => NewPool().ConnectionStringFor("reserved with every thread-pool thread held"), PatienceForReservingAndResettingADatabase))
              .Must().Satisfy(it => it.StartsWith($"{PoolName}_", StringComparison.Ordinal));
}
