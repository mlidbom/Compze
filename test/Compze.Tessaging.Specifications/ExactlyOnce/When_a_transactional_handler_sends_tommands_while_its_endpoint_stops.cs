using Compze.Must;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>The Worker's handler of a <see cref="DeferredStep"/> sends tommands 2 and 3 while the Worker stops.</summary>
public abstract class When_a_transactional_handler_sends_tommands_while_its_endpoint_stops : SendDuringStopSpecification
{
   async Task StopWorkerDuringStepAsync()
   {
      await SendStepToWorkerAsync();
      await StopWorkerDuringHandlingAsync();
   }

   public class to_a_connected_receiver_that_has_handled_tommand_1 : When_a_transactional_handler_sends_tommands_while_its_endpoint_stops
   {
      protected override async Task InitializeAsyncInternal()
      {
         await RestartHostAsync(Receiver);
         await SendFromWorkerAsync(1);
         await Receiver.AwaitHandledCountAsync(1);
         await StopWorkerDuringStepAsync();
      }

      [PCT] public void both_sends_succeed() => HandlersSendFailures.Must().BeEmpty();

      [PCT] public void the_receiver_has_not_been_sent_the_tommands_when_the_endpoint_has_stopped() => Receiver.HandledNumbers.Must().SequenceEqual([1]);

      public class after_the_endpoint_has_started_again_and_sent_tommand_4 : to_a_connected_receiver_that_has_handled_tommand_1
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await RestartHostAsync(Receiver);
            await SendFromWorkerAsync(4);
            await Receiver.AwaitHandledCountAsync(4);
            await Host.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void the_receiver_has_handled_each_tommand_once_in_the_order_they_were_sent() => Receiver.HandledNumbers.Must().SequenceEqual([1, 2, 3, 4]);

         [PCT] public void the_handler_has_run_once() => StepHandlingAttemptCount.Must().Be(1);
      }
   }

   ///<summary>The Worker discovered the Receiver before its latest start, and the Receiver has not run since.</summary>
   public class to_a_known_receiver_that_is_down_after_the_endpoint_sent_it_tommand_1 : When_a_transactional_handler_sends_tommands_while_its_endpoint_stops
   {
      protected override async Task InitializeAsyncInternal()
      {
         await RestartHostAsync(Receiver);
         await RestartHostAsync();
         await SendFromWorkerAsync(1);
         await StopWorkerDuringStepAsync();
      }

      [PCT] public void both_sends_succeed() => HandlersSendFailures.Must().BeEmpty();

      public class after_both_endpoints_have_started_and_the_sender_has_sent_tommand_4 : to_a_known_receiver_that_is_down_after_the_endpoint_sent_it_tommand_1
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await RestartHostAsync(Receiver);
            await SendFromWorkerAsync(4);
            await Receiver.AwaitHandledCountAsync(4);
            await Host.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void the_receiver_has_handled_each_tommand_once_in_the_order_they_were_sent() => Receiver.HandledNumbers.Must().SequenceEqual([1, 2, 3, 4]);
      }
   }

   ///<summary>The Worker stops since a new instance of it requests the endpoint, as a new process does, and hands itself over to it.</summary>
   public class to_a_connected_receiver_and_a_new_process_takes_the_endpoint_over_and_sends_tommand_4 : When_a_transactional_handler_sends_tommands_while_its_endpoint_stops
   {
      protected override async Task InitializeAsyncInternal()
      {
         await RestartHostAsync(Receiver);
         await SendFromWorkerAsync(1);
         await SendStepToWorkerAsync();
         await HandWorkerOverDuringHandlingAsync();
         await SendFromWorkerAsync(4);
         await Receiver.AwaitHandledCountAsync(4);
         await Host.AwaitNoTessagesInFlightAsync();
      }

      [PCT] public void the_receiver_has_handled_each_tommand_once_in_the_order_they_were_sent() => Receiver.HandledNumbers.Must().SequenceEqual([1, 2, 3, 4]);

      [PCT] public void the_handler_has_run_once() => StepHandlingAttemptCount.Must().Be(1);
   }

   ///<summary>The Worker discovered the Receiver before its latest start, and is connected to the SecondReceiver as it stops.</summary>
   public class and_knows_two_receivers_one_of_them_connected : When_a_transactional_handler_sends_tommands_while_its_endpoint_stops
   {
      protected override async Task InitializeAsyncInternal()
      {
         await RestartHostAsync(Receiver);
         await RestartHostAsync(SecondReceiver);
         await StopWorkerDuringStepAsync();
      }

      [PCT] public void both_sends_succeed() => HandlersSendFailures.Must().BeEmpty();

      public class after_the_endpoint_has_started_again : and_knows_two_receivers_one_of_them_connected
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await RestartHostAsync(SecondReceiver);
            await SecondReceiver.AwaitHandledCountAsync(2);
         }

         [PCT] public void the_receiver_that_was_connected_has_handled_the_tommands() => SecondReceiver.HandledNumbers.Must().SequenceEqual([2, 3]);
      }
   }

   ///<summary>The Worker discovered each receiver before its latest start, and neither has run since.</summary>
   public class and_knows_two_receivers_neither_of_them_connected : When_a_transactional_handler_sends_tommands_while_its_endpoint_stops
   {
      protected override async Task InitializeAsyncInternal()
      {
         await RestartHostAsync(Receiver);
         await RestartHostAsync(SecondReceiver);
         await RestartHostAsync();
         await StopWorkerDuringStepAsync();
         await Host.AwaitHandlingFailureAsync<DeferredStep>();
      }

      [PCT] public void both_sends_fail_saying_that_more_than_one_known_peer_handles_the_type_and_that_the_endpoint_was_stopping()
      {
         HandlersSendFailures.Count.Must().Be(2);
         foreach(var failure in HandlersSendFailures)
            failure.Message.Must().Contain(nameof(NumberedExactlyOnceTommand)).Contain("More than one known peer").Contain("the endpoint was stopping");
      }
   }

   public class and_knows_no_receiver : When_a_transactional_handler_sends_tommands_while_its_endpoint_stops
   {
      Exception _handlingFailure = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await RestartHostAsync();
         await StopWorkerDuringStepAsync();
         _handlingFailure = (await Host.AwaitHandlingFailureAsync<DeferredStep>()).Exception;
      }

      [PCT] public void both_sends_fail_with_a_NoHandlerForTessageTypeException_saying_that_the_endpoint_was_stopping() =>
         AssertAreNoHandlerFailuresOfStoppingEndpoint(HandlersSendFailures, nameof(NumberedExactlyOnceTommand));

      [PCT] public void an_asynchronous_and_a_synchronous_send_that_already_waited_for_a_receiver_fail_the_same_way_without_waiting_any_longer() =>
         AssertAreNoHandlerFailuresOfStoppingEndpoint(WaitingSendFailures, nameof(UnhandledTommand));

      [PCT] public void the_handling_attempt_fails_with_the_sends_exception_and_the_retry_policy_gives_up() => _handlingFailure.Must().Be(HandlersSendFailures[0]);

      static void AssertAreNoHandlerFailuresOfStoppingEndpoint(IReadOnlyList<Exception> failures, string tommandTypeName)
      {
         failures.Count.Must().Be(2);
         foreach(var failure in failures)
         {
            failure.Must().BeAssignableTo<NoHandlerForTessageTypeException>();
            failure.Message.Must().Contain(tommandTypeName).Contain("the endpoint was stopping");
         }
      }
   }
}
