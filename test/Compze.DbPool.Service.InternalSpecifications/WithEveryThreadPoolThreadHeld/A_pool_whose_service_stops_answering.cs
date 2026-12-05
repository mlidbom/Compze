using System.Diagnostics;
using Compze.DbPool.Service.InternalSpecifications.Network;
using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Service.InternalSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>A pool whose process has found its DbPool service, through a proxy that then stops answering, as a service that hangs: connections<br/>
/// to it are made, and wait unanswered. The pool's first reservation, made with every thread-pool thread held, ends once the service has<br/>
/// given no answer for the 45 seconds a pool waits for one, saying that the service is unreachable: the socket's own receive timeout ends<br/>
/// the wait, which needs no thread-pool thread to fire.</summary>
public class A_pool_whose_service_stops_answering : DbPoolServiceSpecification
{
   static readonly TimeSpan PatienceForAnAnswer = TimeSpan.FromSeconds(45);

   AProxyInFrontOfTheService _proxy = null!;
   Exception? _thrown;
   TimeSpan _tookUntilItEnded;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      _proxy = new AProxyInFrontOfTheService(ServiceAddress);
      PointThePoolsAt(_proxy.Address);
      await NewPool().ConnectionStringForAsync("reserved as the process finds the service");
      await _proxy.StopsAnsweringAsync();
      var pool = NewPool();
      var stopwatch = Stopwatch.StartNew();
      _thrown = EveryThreadPoolThreadHeld.Run(() => ThrownBy(() => pool.ConnectionStringFor("reserved once the service stopped answering")), PatienceForAnAnswer + TimeSpan.FromSeconds(30));
      _tookUntilItEnded = stopwatch.Elapsed;
   }

   protected override async Task DisposeAsyncInternal()
   {
      _proxy.AnswersAgain();
      await ReturnThePoolsAsync();
      await _proxy.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   static Exception? ThrownBy(Action reservation)
   {
      try
      {
         reservation();
         return null;
      }
#pragma warning disable CA1031 // What the reservation threw is what the specification asserts on.
      catch(Exception thrown)
#pragma warning restore CA1031
      {
         return thrown;
      }
   }

   [PCT] public void the_reservation_ends_saying_that_the_service_is_unreachable_and_gave_no_answer_within_45_seconds() =>
      (_thrown?.Message).Must().Contain("has been unreachable for").Contain("gave no answer within 45 seconds");

   [PCT] public void the_reservation_ends_no_more_than_5_seconds_after_the_patience_for_an_answer_has_passed() =>
      _tookUntilItEnded.Must().BeGreaterThanOrEqualTo(PatienceForAnAnswer - TimeSpan.FromMilliseconds(100)).BeLessThan(PatienceForAnAnswer + TimeSpan.FromSeconds(5));
}
