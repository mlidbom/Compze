using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce.RequiredPeers;

///<summary>A unit of work of the Shop, which requires Billing, publishes number 1 and an arrival. The Shop discovers Billing, which subscribes to<br/>
/// numbers, and only then does the unit of work commit. Then the Shop publishes number 2.</summary>
public class When_a_unit_of_work_publishes_before_a_required_peer_is_discovered_and_commits_after_it : RequiredPeerSpecification
{
   readonly IThreadGate _commitGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "Commit");

   protected override async Task InitializeAsyncInternal()
   {
      await StartShopAsync(Billing);
      var unitOfWorkCompletion = Shop.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(Number(1));
         await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(Arrival("Ada"));
         await _commitGate.AwaitPassThroughAsync();
      });
      await _commitGate.AwaitQueueLengthEqualToAsync(1);

      await Billing.StartAsync(Subscriptions.Numbers);
      await DiscoverAsync(Billing);
      _commitGate.Open();
      await unitOfWorkCompletion;
      await PublishAsync(Number(2));
   }

   [PCT] public async Task the_peer_receives_the_numbers_in_order_and_nothing_else() => (await Billing.NextHandledAsync(2)).Must().SequenceEqual(["number 1", "number 2"]);

   [PCT] public async Task the_outbox_stores_nothing_but_the_last_tevent_it_received()
   {
      await Billing.NextHandledAsync(2);
      await AwaitCleanupLeavingAsync(Billing, "2 received");
      ShopsDatabase.CountRowsByTableSuffix("OutboxTessages").Must().Be(1L);
      ShopsDatabase.CountRowsByTableSuffix("OutboxHeldTevents").Must().Be(0L);
   }
}
