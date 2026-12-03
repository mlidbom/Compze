using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.Specifications.Restarts;

///<summary>The restarted service listens at the same registry server port, and its endpoint elsewhere: the pools find it again through the<br/>
/// registry, and it honours the reservations its reservation table holds. It may create two databases only.</summary>
public class A_service_restarted_while_a_pool_holds_a_database : DbPoolServiceSpecification
{
   const string Table = "written_before_the_restart";
   DbPool _holder = null!;
   string _held = "", _reservedAfterTheRestart = "";

   protected override int MaximumNumberOfDatabases => 2;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _holder = NewPool();
      _held = await _holder.ConnectionStringForAsync("held through the restart");
      await Instance.CreateTableAsync(_held, Table);
      await RestartTheServiceAsync();
      _reservedAfterTheRestart = await NewPool().ConnectionStringForAsync("reserved after the restart");
   }

   [PCT] public void a_pool_that_reserves_after_the_restart_is_given_another_database() =>
      Instance.DatabaseNamed(_reservedAfterTheRestart).Must().NotBe(Instance.DatabaseNamed(_held));

   [PCT] public async Task the_held_database_keeps_what_its_pool_wrote() => (await Instance.HasTableAsync(_held, Table)).Must().BeTrue();

   public class and_the_pool_holding_the_database_returns_it : A_service_restarted_while_a_pool_holds_a_database
   {
      string _reservedAfterTheReturn = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _holder.Dispose();
         _reservedAfterTheReturn = await NewPool().ConnectionStringForAsync("reserved after the return");
      }

      [PCT] public void a_pool_that_reserves_next_is_given_the_returned_database() =>
         Instance.DatabaseNamed(_reservedAfterTheReturn).Must().Be(Instance.DatabaseNamed(_held));

      [PCT] public async Task the_returned_database_was_emptied() => (await Instance.HasTableAsync(_reservedAfterTheReturn, Table)).Must().BeFalse();
   }
}
