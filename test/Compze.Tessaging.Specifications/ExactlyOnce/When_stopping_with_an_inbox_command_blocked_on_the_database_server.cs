using System.Text.RegularExpressions;
using Compze.Internals.Contracts;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.SystemBX;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_stopping_with_an_inbox_command_blocked_on_the_database_server() : ExactlyOnceSenderAndReceiverSpecification(RetryPolicy.GiveUpAfter(TimeSpan.Zero))
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

   protected override async Task InitializeAsyncInternal()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.PgSql or SqlLayer.MySql, "This specification holds a command on a database server.");
      await StartHostAsync();
   }

   [PCT] public Task a_cancelled_claim_consumes_no_handling_attempt_and_the_successor_handles_both_tommands_in_order() =>
      StopBeforeHandlingAsync(sql => Regex.IsMatch(sql, @"SELECT 1 FROM \w+_InboxTessages\b"));

   [PCT] public Task cancelling_the_provisional_delete_of_its_row_leaves_the_handler_unentered_and_both_tommands_recover_in_order() =>
      StopBeforeHandlingAsync(sql => Regex.IsMatch(sql, @"DELETE FROM \w+_InboxTessages\b"));

   async Task StopBeforeHandlingAsync(Func<string, bool> holdsTheCommand)
   {
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(ReceiversDatabase, holdsTheCommand))
      {
         await SendAsync(1);
         await blocked.AwaitBlockedAsync(TestTimeout);
         await SendAsync(2);
         await StopReceiverAsync(new CancellationToken(canceled: true)).WaitAsync(TestTimeout);
         HandlingAttempts.Must().BeEmpty();
      }
      await DisposeHostWithoutAwaitingTessagesInFlightAsync();
      await StartHostAsync();
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1, 2]);
      (await GetFailedTessagesAsync(ReceiversAdministration)).FailedTessages.Must().BeEmpty();
   }

   [PCT] public async Task a_stop_interrupts_the_republishers_page_read_and_the_successor_republishes_the_same_failed_handling_attempt()
   {
      var mark = await FailFirstTommandAsync();
      var database = ReceiversDatabase;
      await DisposeHostWithoutAwaitingTessagesInFlightAsync();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(database, sql => sql.ContainsOrdinal("@PageSize") && sql.ContainsOrdinal("MarkedFailedUtc")))
      {
         await StartHostAsync();
         await blocked.AwaitBlockedAsync(TestTimeout);
         await StopReceiverAsync(CancellationToken.None).WaitAsync(TestTimeout);
      }
      await DisposeHostWithoutAwaitingTessagesInFlightAsync();
      await StartHostAsync();
      await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(3, timeout: WaitTimeout.Seconds(15));
      await DisposeHostWithoutAwaitingTessagesInFlightAsync();
      ObservedTommandFailureMarks.Count.Must().Be(2);
      ObservedTommandFailureMarks[^1].TessageId.Must().Be(mark.Id);
      ObservedTommandFailureMarks[^1].MarkedFailedAt.Must().Be(mark.MarkedFailedAt);
      ObservedTommandFailureMarks[^1].FailedHandlingAttempts.Must().Be(mark.FailedHandlingAttempts);
   }

   [PCT] public async Task stopping_a_blocked_retry_leaves_the_original_mark_for_the_successor_to_retry_once()
   {
      var mark = await FailFirstTommandAsync();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(ReceiversDatabase, sql => sql.ContainsOrdinal("FailedWrappedTeventTypeId = NULL")))
      {
         var retry = ReceiversAdministration.Navigator.PostAsync(mark.Retry._assert().NotNull());
         await blocked.AwaitBlockedAsync(TestTimeout);
         await StopReceiverAsync(new CancellationToken(canceled: true)).WaitAsync(TestTimeout);
         await InvokingAsync(() => retry).Must().ThrowAsync<OperationCanceledException>();
      }
      await DisposeHostWithoutAwaitingTessagesInFlightAsync();
      await StartHostAsync();
      var remaining = (await GetFailedTessagesAsync(ReceiversAdministration)).FailedTessages.Single();
      remaining.MarkedFailedAt.Must().Be(mark.MarkedFailedAt);
      remaining.FailedHandlingAttempts.Must().Be(1);
      await ReceiversAdministration.Navigator.PostAsync(remaining.Retry._assert().NotNull());
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([2, 1]);
   }
}
