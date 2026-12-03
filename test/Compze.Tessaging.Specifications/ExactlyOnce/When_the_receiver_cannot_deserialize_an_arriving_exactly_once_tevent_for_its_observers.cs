using Compze.Internals.SystemCE;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_the_receiver_cannot_deserialize_an_arriving_exactly_once_tevent_for_its_observers() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   TaskStatus _receiversStoppedTaskStatus;
   IReadOnlyList<string> _messagesOfWhatStoppedTheReceiver = [];
   IReadOnlyList<int> _teventsHandledBeforeTheRestart = [];
   NumberedExactlyOnceTevent _first = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      //Once a tommand has been handled, the Sender's delivery stream to the Receiver has loaded its backlog, so the Receiver is
      //the first to deserialize the tevents published from now on.
      await SendAsync(1);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(30));
      _first = NumberedExactlyOnceTevent.WhoseFirstDeserializationFails(1);
      //In one unit of work, so that the second is in the Sender's outbox before the first can stop the Receiver, and the host
      //with it.
      await PublishInOneUnitOfWorkAsync(_first, new NumberedExactlyOnceTevent(2));
      await AwaitTheReceiverStoppingOrAsync(() => HandledTeventNumbers.Contains(2), Patience);

      _receiversStoppedTaskStatus = Receiver.Stopped.Status;
      _messagesOfWhatStoppedTheReceiver = MessagesOfWhatStoppedTheReceiver;
      _teventsHandledBeforeTheRestart = HandledTeventNumbers;

      await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync();
      await StartHostAsync();
      await HandledTeventsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(30));
      //Disposed once at rest, so that a tevent delivered again is seen if it is handled again.
      await DisposeHostAsync();
   }

   [PCT] public void the_receivers_Stopped_task_faults() => _receiversStoppedTaskStatus.Must().Be(TaskStatus.Faulted);

   [PCT] public void the_fault_identifies_the_tevent_the_receiver_could_not_register() =>
      _messagesOfWhatStoppedTheReceiver.Must().Satisfy(messages => messages.Any(it => it.ContainsOrdinal("could not register") && it.ContainsOrdinal(_first.Id.ToString())));

   [PCT] public void the_fault_carries_the_failure() =>
      _messagesOfWhatStoppedTheReceiver.Must().Satisfy(messages => messages.Any(it => it.ContainsOrdinal("Intentional failure of the first deserialization")));

   [PCT] public void the_receiver_handles_neither_tevent_before_it_is_started_again() => _teventsHandledBeforeTheRestart.Must().BeEmpty();

   [PCT] public void started_again_the_receiver_handles_both_tevents_once_each_in_the_order_they_were_published() =>
      HandledTeventNumbers.Must().SequenceEqual([1, 2]);

   [PCT] public void started_again_the_receiver_observes_both_tevents_once_each_in_the_order_they_were_published() =>
      ObservedTeventNumbers.Must().SequenceEqual([1, 2]);
}
