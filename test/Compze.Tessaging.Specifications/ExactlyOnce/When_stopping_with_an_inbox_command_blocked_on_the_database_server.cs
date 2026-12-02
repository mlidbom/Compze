using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Internals.SystemCE;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_stopping_with_an_inbox_command_blocked_on_the_database_server() : ExactlyOnceSenderAndReceiverSpecification(RetryPolicy.GiveUpAfter(TimeSpan.Zero))
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   protected override async Task InitializeAsyncInternal()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.PgSql or SqlLayer.MySql, "This specification holds a command on a database server.");
      await StartHostAsync();
   }

   string ReceiverConnectionString => Receiver.ServiceLocator.Resolve<DbPool.DbPool>().ConnectionStringFor(ReceiversId.ToString());

   [PCT] public Task a_cancelled_claim_consumes_no_try_and_the_successor_handles_both_tommands_in_order() =>
      StopBeforeHandlingAsync(sql => sql.ContainsOrdinal("READPAST") || sql.ContainsOrdinal("FOR UPDATE SKIP LOCKED"));

   [PCT] public Task cancelling_the_provisional_success_write_leaves_the_handler_unentered_and_both_tommands_recover_in_order() =>
      StopBeforeHandlingAsync(sql => sql.ContainsOrdinal("UPDATE") && sql.ContainsOrdinal("SET Status ="));

   async Task StopBeforeHandlingAsync(Func<string, bool> holdsTheCommand)
   {
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(ReceiverConnectionString, holdsTheCommand))
      {
         await SendAsync(1);
         await blocked.AwaitBlockedAsync(Patience);
         await SendAsync(2);
         await StopTheReceiverAsync(new CancellationToken(canceled: true)).WaitAsync(Patience);
         Tries.Must().BeEmpty();
      }
      await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync();
      await StartHostAsync();
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1, 2]);
      (await FailedTessagesOfAsync(ReceiversAdministration)).FailedTessages.Must().BeEmpty();
   }

   [PCT] public async Task a_stop_interrupts_the_republishers_page_read_and_the_successor_republishes_the_same_failed_try()
   {
      var mark = await FailTheFirstTommandAsync();
      var connectionString = ReceiverConnectionString;
      await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(connectionString, sql => sql.ContainsOrdinal("@PageSize") && sql.ContainsOrdinal("MarkedFailedUtc")))
      {
         await StartHostAsync();
         await blocked.AwaitBlockedAsync(Patience);
         await StopTheReceiverAsync(CancellationToken.None).WaitAsync(Patience);
      }
      await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync();
      await StartHostAsync();
      await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(3, timeout: WaitTimeout.Seconds(15));
      await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync();
      MarksOfExactlyOnceTommandsTheReceiverObserved.Count.Must().Be(2);
      MarksOfExactlyOnceTommandsTheReceiverObserved[^1].TessageId.Must().Be(mark.Id);
      MarksOfExactlyOnceTommandsTheReceiverObserved[^1].MarkedFailedUtc.Must().Be(mark.MarkedFailedUtc);
      MarksOfExactlyOnceTommandsTheReceiverObserved[^1].FailedTries.Must().Be(mark.FailedTries);
   }

   [PCT] public async Task stopping_a_blocked_retry_leaves_the_original_mark_for_the_successor_to_retry_once()
   {
      var mark = await FailTheFirstTommandAsync();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(ReceiverConnectionString, sql => sql.ContainsOrdinal("FailedWrappedTeventTypeId = NULL")))
      {
         var retry = ReceiversAdministration.ThisEndpoint.PostAsync(mark.Retry);
         await blocked.AwaitBlockedAsync(Patience);
         await StopTheReceiverAsync(new CancellationToken(canceled: true)).WaitAsync(Patience);
         await InvokingAsync(() => retry).Must().ThrowAsync<OperationCanceledException>();
      }
      await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync();
      await StartHostAsync();
      var remaining = (await FailedTessagesOfAsync(ReceiversAdministration)).FailedTessages.Single();
      remaining.MarkedFailedUtc.Must().Be(mark.MarkedFailedUtc);
      remaining.FailedTries.Must().Be(1);
      await ReceiversAdministration.ThisEndpoint.PostAsync(remaining.Retry);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([2, 1]);
   }

   async Task<FailedTessage> FailTheFirstTommandAsync()
   {
      TriesOfTheFirstTommandThatFail = 1;
      await SendAsync(1);
      await SendAsync(2);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      return (await FailedTessagesOfAsync(ReceiversAdministration)).FailedTessages.Single();
   }
}
