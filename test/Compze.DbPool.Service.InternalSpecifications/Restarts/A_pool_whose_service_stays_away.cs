using System.Diagnostics;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Service.InternalSpecifications.Restarts;

///<summary>The process has found the service, which then stops, and nothing listens at its address: a reservation tries again until the<br/>
/// service has been unreachable for 30 seconds, then says so, which tells an unreachable service from a full pool and from a refusal.</summary>
public class A_pool_whose_service_stays_away : DbPoolServiceSpecification
{
   static readonly TimeSpan PatienceWithAnUnreachableService = TimeSpan.FromSeconds(30);

   string _whyItFailed = "";
   TimeSpan _tookUntilItFailed;

   public A_pool_whose_service_stays_away() => RunsInOneDIContainersRunAlone();

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await NewPool().ConnectionStringForAsync("reserved as the process finds the service");
      await ReturnThePoolsAsync();
      await StopTheServiceAsync();
      var stopwatch = Stopwatch.StartNew();
      _whyItFailed = (await InvokingAsync(() => NewPool().ConnectionStringForAsync("reserved while the service stays away")).Must().ThrowAsync<Exception>()).Which.Message;
      _tookUntilItFailed = stopwatch.Elapsed;
   }

   [PCT] public void the_reservation_fails_saying_that_the_service_has_been_unreachable_and_that_nothing_listens_at_its_address() =>
      _whyItFailed.Must().StartWith("The DbPool service at").Contain("has been unreachable for").Contain(": nothing listens at");

   [PCT] public void the_reservation_fails_once_the_service_has_been_unreachable_for_30_seconds() =>
      _tookUntilItFailed.Must().BeGreaterThanOrEqualTo(PatienceWithAnUnreachableService - TimeSpan.FromSeconds(1)).BeLessThan(PatienceWithAnUnreachableService + TimeSpan.FromSeconds(5));
}
