using System.Text.RegularExpressions;
using Compze.DependencyInjection;
using Compze.Internals.SystemCE;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>An endpoint whose database fails to register an exactly-once tessage that arrives for it stops: a fatal failure<br/>
/// (<see cref="IEndpoint.Stopped"/>). Its sender keeps that tessage, and those it sent after it, in its outbox, and delivers<br/>
/// them once the endpoint runs again.</summary>
public class When_the_receivers_database_fails_to_register_an_arriving_exactly_once_tommand() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   TaskStatus _receiversStoppedTaskStatus;
   IReadOnlyList<string> _messagesOfWhatStoppedTheReceiver = [];
   IReadOnlyList<int> _tommandsHandledBeforeTheRestart = [];

   string ReceiversConnectionString => Receiver.ServiceLocator.Resolve<DbPool.IDbPool>().ConnectionStringFor(ReceiversId.ToString());

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      using(InjectedDatabaseCommandFailure.OfTheNextCommand(ReceiversConnectionString, sql => Regex.IsMatch(sql, @"INSERT INTO \w+_InboxTessages\b")))
      {
         //In one unit of work, so that the second is in the Sender's outbox before the first can stop the Receiver, and the
         //host with it.
         await SendInOneUnitOfWorkAsync(1, 2);
         await AwaitTheReceiverStoppingOrAsync(() => HandledTommandNumbers.Count == 2, Patience);
      }

      _receiversStoppedTaskStatus = Receiver.Stopped.Status;
      _messagesOfWhatStoppedTheReceiver = MessagesOfWhatStoppedTheReceiver;
      _tommandsHandledBeforeTheRestart = HandledTommandNumbers;

      await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync();
      await StartHostAsync();
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(30));
      //Disposed once at rest, so that a tommand delivered again is seen if it is handled again.
      await DisposeHostAsync();
   }

   [PCT] public void the_receivers_Stopped_task_faults() => _receiversStoppedTaskStatus.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_fault_says_the_receiver_could_not_register_the_first_tommand() =>
      _messagesOfWhatStoppedTheReceiver.Must().Satisfy(messages => messages.Any(it => it.ContainsOrdinal("could not register") && it.ContainsOrdinal(IdOfTheTommand(1).ToString())));

   [PCT] public void the_fault_carries_the_error_the_database_answered_with() =>
      _messagesOfWhatStoppedTheReceiver.Must().Satisfy(messages => messages.Any(it => it.ContainsOrdinal(InjectedDatabaseCommandFailure.MissingTable)));

   [PCT] public void the_receiver_handles_neither_tommand_before_it_is_started_again() => _tommandsHandledBeforeTheRestart.Must().BeEmpty();

   [PCT] public void started_again_the_receiver_handles_both_tommands_once_each_in_the_order_they_were_sent() =>
      HandledTommandNumbers.Must().SequenceEqual([1, 2]);
}
