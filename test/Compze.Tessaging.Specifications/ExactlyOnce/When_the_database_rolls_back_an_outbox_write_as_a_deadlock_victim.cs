using System.Text.RegularExpressions;
using Compze.Must;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_the_database_rolls_back_an_outbox_write_as_a_deadlock_victim() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   [PCT] public Task a_new_numbering_round_delivers_the_committed_tommands_in_order() =>
      VerifyRecoveryAsync(sql => sql.Contains("SET LastAssignedSequenceNumber = @LastAssigned", StringComparison.Ordinal));

   [PCT] public Task the_sender_retries_the_mark_and_the_receiver_handles_the_batch_once() =>
      VerifyRecoveryAsync(sql => Regex.IsMatch(sql, @"SET (d\.)?IsReceived = (1|true)"));

   async Task VerifyRecoveryAsync(Func<string, bool> matches)
   {
      await StartHostAsync();
      using(var failure = await InjectedDatabaseCommandFailure.InjectDeadlockOnNextCommandAsync(SendersDatabase, matches))
      {
         await SendInOneUnitOfWorkAsync(1, 2);
         await failure.Injected.WaitAsync(TimeSpan.FromSeconds(30));
         await failure.Retried.WaitAsync(TimeSpan.FromSeconds(30));
         await SendAsync(3);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(3, timeout: WaitTimeout.Seconds(30));
      }
      (await DisposeHostAsync()).Must().BeNull();
      HandledTommandNumbers.Must().SequenceEqual([1, 2, 3]);
   }
}
