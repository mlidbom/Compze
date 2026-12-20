using System.Text.RegularExpressions;
using Compze.Must;
using Compze.SystemBX;
using Compze.Tessaging.Endpoints;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>An endpoint whose database fails to register an exactly-once tessage that arrives for it stops: a fatal failure<br/>
/// (<see cref="IEndpoint.Stopped"/>). Its sender stores that tessage, and those it sent after it, in its outbox, and delivers<br/>
/// them once the endpoint runs again.</summary>
public class When_the_receivers_database_fails_to_register_an_arriving_exactly_once_tommand() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

   TaskStatus _receiversStoppedTaskStatus;
   IReadOnlyList<string> _receiverFailureMessages = [];
   IReadOnlyList<int> _tommandsHandledBeforeRestart = [];

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      using(InjectedDatabaseCommandFailure.OfTheNextCommand(ReceiversDatabase, sql => Regex.IsMatch(sql, @"INSERT INTO \w+_InboxTessages\b")))
      {
         //In one unit of work, so that the second is in the Sender's outbox before the first can stop the Receiver, and the
         //host with it.
         await SendInUnitOfWorkAsync(1, 2);
         await AwaitReceiverStopOrConditionAsync(() => HandledTommandNumbers.Count == 2, TestTimeout);
      }

      _receiversStoppedTaskStatus = Receiver.Stopped.Status;
      _receiverFailureMessages = ReceiverFailureMessages;
      _tommandsHandledBeforeRestart = HandledTommandNumbers;

      await DisposeHostWithoutAwaitingTessagesInFlightAsync();
      await StartHostAsync();
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(30));
      //Disposed once no tessages are in flight, so that a tommand delivered again is seen if it is handled again.
      await DisposeHostAsync();
   }

   [PCT] public void the_receivers_Stopped_task_faults() => _receiversStoppedTaskStatus.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_fault_says_the_receiver_could_not_register_the_first_tommand() =>
      _receiverFailureMessages.Must().Satisfy(messages => messages.Any(it => it.ContainsOrdinal("could not register") && it.ContainsOrdinal(GetTommandId(1).ToString())));

   [PCT] public void the_fault_carries_the_error_the_database_returned() =>
      _receiverFailureMessages.Must().Satisfy(messages => messages.Any(it => it.ContainsOrdinal(InjectedDatabaseCommandFailure.MissingTable)));

   [PCT] public void the_receiver_handles_neither_tommand_before_it_is_started_again() => _tommandsHandledBeforeRestart.Must().BeEmpty();

   [PCT] public void started_again_the_receiver_handles_both_tommands_once_each_in_the_order_they_were_sent() =>
      HandledTommandNumbers.Must().SequenceEqual([1, 2]);
}
