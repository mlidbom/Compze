using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Service.InternalSpecifications.Refusals;

///<summary>The service may create one database only, and another pool holds it: once a reservation has waited as long as the service lets a<br/>
/// pool wait, the service refuses it, saying that no database was ready, which tells a full pool from a service that is unreachable.</summary>
public class A_pool_waiting_for_a_database_while_the_only_one_is_held : DbPoolServiceSpecification
{
   string _refusal = "";

   protected override int MaximumNumberOfDatabases => 1;

   protected override TimeSpan HowLongAPoolWaits => TimeSpan.FromSeconds(2);

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await NewPool().ConnectionStringForAsync("holds the only database");
      _refusal = (await InvokingAsync(() => NewPool().ConnectionStringForAsync("waits for a database")).Must().ThrowAsync<Exception>()).Which.Message;
   }

   [PCT] public void the_reservation_is_refused_saying_that_no_database_was_ready_within_2_seconds() =>
      _refusal.Must().StartWith("The DbPool service refused: No database of").Contain("was ready within 2 seconds");
}
