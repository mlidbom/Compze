using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Resets;

///<summary>A pool returns its database while a connection that outlived the pool, as a test's leaked one may, holds a lock on a table in it, in<br/>
/// a transaction left open: the service's reset of the database waits for the lock. The service may create two databases.</summary>
public class While_the_reset_of_a_returned_database_waits_for_a_lock_on_it : DbPoolServiceSpecification
{
   const string Table = "locked_by_a_leaked_connection";
   OpenTransaction _leakedConnectionsTransaction = null!;
   string _returned = "", _reservedWhileTheResetWaits = "";

   protected override int MaximumNumberOfDatabases => 2;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      var holder = NewPool();
      _returned = await holder.ConnectionStringForAsync("returned while a lock is held on it");
      await Instance.CreateTableAsync(_returned, Table);
      _leakedConnectionsTransaction = await Instance.OpenTransactionHoldingALockOnAsync(_returned, Table);
      holder.Dispose();
      _reservedWhileTheResetWaits = await NewPool().ConnectionStringForAsync("reserved while the reset waits");
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _leakedConnectionsTransaction.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void a_pool_that_reserves_is_given_another_database() =>
      Instance.DatabaseNamed(_reservedWhileTheResetWaits).Must().NotBe(Instance.DatabaseNamed(_returned));

   public class and_then_the_lock_is_released : While_the_reset_of_a_returned_database_waits_for_a_lock_on_it
   {
      string _reservedAfterTheRelease = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _leakedConnectionsTransaction.DisposeAsync();
         _reservedAfterTheRelease = await NewPool().ConnectionStringForAsync("reserved after the lock was released");
      }

      [PCT] public void a_pool_that_reserves_next_is_given_the_returned_database() =>
         Instance.DatabaseNamed(_reservedAfterTheRelease).Must().Be(Instance.DatabaseNamed(_returned));

      [PCT] public async Task the_database_was_emptied() => (await Instance.HasTableAsync(_reservedAfterTheRelease, Table)).Must().BeFalse();
   }
}
