using Compze.DependencyInjection;
using Compze.Internals.SystemCE;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_the_inbox_cannot_persist_a_handling_failure() : ExactlyOnceSenderAndReceiverSpecification(RetryPolicy.GiveUpAfter(TimeSpan.Zero))
{
   [PCT] public Task failing_to_record_a_failed_try_stops_the_receiver_and_restart_handles_both_tommands_in_order() =>
      VerifyStopAndRestartAsync(sql => sql.ContainsOrdinal("SET ExceptionCount = ExceptionCount + 1"));

   [PCT] public Task failing_to_mark_a_tommand_failed_stops_the_receiver_and_restart_handles_both_tommands_in_order() =>
      VerifyStopAndRestartAsync(sql => sql.ContainsOrdinal("MarkedFailedUtc = @MarkedFailedUtc"));

   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   async Task VerifyStopAndRestartAsync(Func<string, bool> matchesWrite)
   {
      TriesOfTheFirstTommandThatFail = 1;
      await StartHostAsync();
      var database = await Receiver.ServiceLocator.Resolve<DbPool.IDbPool>().ConnectionStringForAsync(ReceiversId.ToString());
      using(var failure = InjectedDatabaseCommandFailure.OfTheNextCommand(database, matchesWrite))
      {
         await SendInOneUnitOfWorkAsync(1, 2);
         await failure.Injected.WaitAsync(Patience);
         await AwaitTheReceiverStoppingOrAsync(() => HandledTommandNumbers.Contains(2), Patience);
      }

      try
      {
         Receiver.Stopped.Status.Must().Be(TaskStatus.Faulted);
         MessagesOfWhatStoppedTheReceiver.Must().Satisfy(messages => messages.Any(it => it.ContainsOrdinal(InjectedDatabaseCommandFailure.MissingTable)));
         HandledTommandNumbers.Must().BeEmpty();
      }
      finally { await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync(); }

      await StartHostAsync();
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(30));
      await DisposeHostAsync();
      HandledTommandNumbers.Must().SequenceEqual([1, 2]);
   }
}
