using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Resets;

///<summary>A pool returns the database it held: the service empties it, and lends it to the next pool that reserves. The service may create<br/>
/// one database only, so the next pool waits for that one.</summary>
public class A_database_its_pool_returned : DbPoolServiceSpecification
{
   string _returned = "", _reservedNext = "";
   long _sessionsOfTheServiceConnectedToIt;

   protected override int MaximumNumberOfDatabases => 1;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _returned = await NewPool().ConnectionStringForAsync("returned");
      await ReturnThePoolsAsync();
      _reservedNext = await NewPool().ConnectionStringForAsync("reserved next");
      _sessionsOfTheServiceConnectedToIt = await Instance.NumberOfTheServicesSessionsConnectedToAsync(Instance.DatabaseNamed(_reservedNext));
   }

   [PCT] public void is_lent_to_the_next_pool_that_reserves() => Instance.DatabaseNamed(_reservedNext).Must().Be(Instance.DatabaseNamed(_returned));

   [PCT] public void no_session_of_the_service_is_left_connected_to_it_once_the_service_has_emptied_it() => _sessionsOfTheServiceConnectedToIt.Must().Be(0L);
}
