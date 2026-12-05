using Compze.DependencyInjection;
using Compze.Internals.SystemCE;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Peers;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_discovery_or_delivery_is_blocked_on_the_database_server() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   protected override Task InitializeAsyncInternal()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.PgSql or SqlLayer.MySql, "This specification holds a command on a database server.");
      return Task.CompletedTask;
   }

   string SenderConnectionString => Sender.ServiceLocator.Resolve<DbPool.IDbPool>().ConnectionStringFor(SendersId.ToString());

   [PCT] public async Task stopping_before_the_advertisement_write_commits_leaves_the_peer_unknown_until_it_is_met_again()
   {
      BuildHost();
      await Sender.StartAsync();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(SenderConnectionString, sql => sql.ContainsOrdinal("DELETE FROM") && sql.ContainsOrdinal("PeerHandledTessageTypes"), afterMatchedSql: true))
      {
         await Receiver.StartAsync();
         await blocked.AwaitBlockedAsync(Patience);
         await Sender.StopAsync().WaitAsync(Patience);
         Sender.ServiceLocator.Resolve<IPeerMemory>().Peers.Must().BeEmpty();
      }
      (await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync()).Must().BeNull();
      var restarted = BuildHost();
      await Sender.StartAsync();
      Sender.ServiceLocator.Resolve<IPeerMemory>().Peers.Must().BeEmpty();
      await Receiver.StartAsync();
      await restarted.AwaitEndpointsHaveMetEachOtherAsync();
      await SendAsync(1);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
   }

   [PCT] public async Task removing_the_peer_interrupts_the_head_predecessor_read_and_both_tommands_recover_in_order()
   {
      await StartHostAsync();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(SenderConnectionString, sql => sql.ContainsOrdinal("SELECT COALESCE(MAX(DeliveryStreamSequenceNumber)")))
      {
         await SendAsync(1);
         await blocked.AwaitBlockedAsync(Patience);
         await SendAsync(2);
         await StopTheReceiverAsync(CancellationToken.None);
         await blocked.AwaitNoLongerBlockedAsync(Patience);
      }
      await AssertBothTommandsRecoverAsync();
   }

   [PCT] public async Task losing_the_peer_while_its_stream_loads_the_backlog_preserves_the_head_for_its_return()
   {
      await StartHostAsync();
      await StopTheReceiverAsync(CancellationToken.None);
      await SendAsync(1);
      await SendAsync(2);
      (await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync()).Must().BeNull();

      BuildHost();
      var backlogReads = 0;
      //The advertisement observer reads the bound rows first. Hold the delivery stream's subsequent backlog read.
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(SenderConnectionString, sql =>
                 sql.ContainsOrdinal("ORDER BY d.DeliveryStreamSequenceNumber") && Interlocked.Increment(ref backlogReads) == 2))
      {
         await Sender.StartAsync();
         await Receiver.StartAsync();
         await blocked.AwaitBlockedAsync(Patience);
         await StopTheReceiverAsync(CancellationToken.None);
         await blocked.AwaitNoLongerBlockedAsync(Patience);
      }
      await AssertBothTommandsRecoverAsync();
   }

   [PCT] public async Task graceful_testing_host_disposal_waits_for_the_visible_connections_backlog_before_it_declares_rest()
   {
      await StartHostAsync();
      await StopTheReceiverAsync(CancellationToken.None);
      await SendAsync(1);
      (await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync()).Must().BeNull();

      var restarted = BuildHost();
      var backlogReads = 0;
      Task<AggregateException?> disposal;
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(SenderConnectionString, sql =>
                 sql.ContainsOrdinal("ORDER BY d.DeliveryStreamSequenceNumber") && Interlocked.Increment(ref backlogReads) == 2))
      {
         await restarted.StartAsync();
         await restarted.AwaitEndpointsHaveMetEachOtherAsync();
         await blocked.AwaitBlockedAsync(Patience);
         disposal = DisposeHostAsync();
         await InvokingAsync(() => disposal.WaitAsync(TimeSpan.FromMilliseconds(250))).Must().ThrowAsync<TimeoutException>();
      }
      (await disposal.WaitAsync(Patience)).Must().BeNull();
      HandledTommandNumbers.Must().SequenceEqual([1]);
   }

   async Task AssertBothTommandsRecoverAsync()
   {
      (await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync()).Must().BeNull();
      await StartHostAsync();
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1, 2]);
   }
}
