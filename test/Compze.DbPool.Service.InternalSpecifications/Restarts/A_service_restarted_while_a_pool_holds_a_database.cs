using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Restarts;

///<summary>The restarted service listens at the same registry server port, and its endpoint elsewhere: the pools find it again through the<br/>
/// registry. It knows nothing of the reservations made before: it resets each database of the pool it finds, the held one too, and lends it<br/>
/// again once empty. It may create one database only, so that it can lend no other.</summary>
public class A_service_restarted_while_a_pool_holds_a_database : DbPoolServiceSpecification
{
   const string Table = "written_before_the_restart";
   string _held = "", _reservedAfterTheRestart = "";

   protected override int MaximumNumberOfDatabases => 1;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _held = await NewPool().ConnectionStringForAsync("held through the restart");
      await Instance.CreateTableAsync(_held, Table);
      await RestartTheServiceAsync();
      _reservedAfterTheRestart = await NewPool().ConnectionStringForAsync("reserved after the restart");
   }

   [PCT] public void a_pool_that_reserves_after_the_restart_is_given_the_held_database() =>
      Instance.DatabaseNamed(_reservedAfterTheRestart).Must().Be(Instance.DatabaseNamed(_held));

   [PCT] public async Task the_held_database_is_emptied_before_it_is_lent_again() =>
      (await Instance.HasTableAsync(_reservedAfterTheRestart, Table)).Must().BeFalse();
}
