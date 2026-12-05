using Compze.DbPool.Service.InternalSpecifications.Network;
using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;

namespace Compze.DbPool.Service.InternalSpecifications.Lending;

///<summary>A pool whose process has found the service, through a proxy that then loses the answer to every other request: the service did what<br/>
/// was asked, the pool got no answer, and made the request again, as it does after a failed exchange. The service may create one database<br/>
/// only, so a reservation made again that reserved another database would wait for one, and be refused.</summary>
public abstract class A_pool_whose_answers_from_the_service_are_lost : DbPoolServiceSpecification
{
   AProxyInFrontOfTheService _proxy = null!;
   string _returnedBeforehand = "";

   protected string Reserved { get; private set; } = "";

   protected int AnswersLost { get; private set; }

   protected override int MaximumNumberOfDatabases => 1;

   protected override TimeSpan HowLongAPoolWaits => TimeSpan.FromSeconds(5);

   protected abstract Task<string> ReserveAsync(IDbPool pool, string reservationName);

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _proxy = new AProxyInFrontOfTheService(ServiceAddress);
      PointThePoolsAt(_proxy.Address);
      var findingTheService = NewPool();
      _returnedBeforehand = Instance.DatabaseNamed(await findingTheService.ConnectionStringForAsync("reserved as the process finds the service"));
      findingTheService.Dispose();
      _proxy.LosesEveryOtherAnswer();
      Reserved = Instance.DatabaseNamed(await ReserveAsync(NewPool(), "reserved while every other answer is lost"));
      await ReturnThePoolsAsync();
      AnswersLost = _proxy.AnswersLost;
   }

   protected override async Task DisposeAsyncInternal()
   {
      await ReturnThePoolsAsync();
      await _proxy.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void the_pool_is_given_the_only_database() => Reserved.Must().Be(_returnedBeforehand);

   [PCT] public void the_answers_to_its_opening_to_its_reservation_and_to_its_return_were_each_lost_once() => AnswersLost.Must().Be(3);

   public class reserving_synchronously : A_pool_whose_answers_from_the_service_are_lost
   {
      protected override Task<string> ReserveAsync(IDbPool pool, string reservationName) => Task.Run(() => pool.ConnectionStringFor(reservationName));
   }

   public class reserving_asynchronously : A_pool_whose_answers_from_the_service_are_lost
   {
      protected override Task<string> ReserveAsync(IDbPool pool, string reservationName) => pool.ConnectionStringForAsync(reservationName);
   }
}
