using Compze.Must;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.AtLeastOnce;

///<summary>The Worker's nontransactional handler of an <see cref="OutsideStep"/> has returned a tevent. The Worker handles the tevent in<br/>
/// the transaction that completes the step, and its handler sends tommands 2 and 3 while the Worker stops.</summary>
public abstract class When_a_nontransactional_handlers_result_leads_to_sends_while_its_endpoint_stops : SendDuringStopSpecification
{
   async Task StopWorkerDuringCompletionAsync()
   {
      await SendOutsideStepToWorkerAsync();
      await StopWorkerDuringHandlingAsync();
   }

   public class to_a_connected_receiver : When_a_nontransactional_handlers_result_leads_to_sends_while_its_endpoint_stops
   {
      protected override async Task InitializeAsyncInternal()
      {
         await RestartHostAsync(Receiver);
         await StopWorkerDuringCompletionAsync();
      }

      [PCT] public void both_sends_succeed() => HandlersSendFailures.Must().BeEmpty();

      public class after_the_endpoint_has_started_again : to_a_connected_receiver
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await RestartHostAsync(Receiver);
            await Receiver.AwaitHandledCountAsync(2);
            await Host.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void the_receiver_has_handled_each_tommand_once_in_the_order_they_were_sent() => Receiver.HandledNumbers.Must().SequenceEqual([2, 3]);

         [PCT] public void the_nontransactional_handler_has_run_once() => OutsideStepHandlingAttemptCount.Must().Be(1);
      }
   }

   public class and_the_endpoint_knows_no_receiver : When_a_nontransactional_handlers_result_leads_to_sends_while_its_endpoint_stops
   {
      AggregateException _stopFailure = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await RestartHostAsync();
         _stopFailure = (await InvokingAsync(StopWorkerDuringCompletionAsync).Must().ThrowAsync<AggregateException>()).Which;
      }

      [PCT] public void the_stop_reports_a_fatal_failure_caused_by_a_NoHandlerForTessageTypeException_that_says_that_the_endpoint_was_stopping()
      {
         _stopFailure.Message.Must().Contain("stopped on a fatal failure");
         var cause = _stopFailure.Flatten().InnerExceptions.Single().InnerException!;
         cause.Must().BeAssignableTo<NoHandlerForTessageTypeException>();
         cause.Message.Must().Contain("the endpoint was stopping");
      }

      public class after_the_endpoint_has_started_again_beside_a_receiver : and_the_endpoint_knows_no_receiver
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await RestartHostAsync(Receiver);
            await Receiver.AwaitHandledCountAsync(2);
            await Host.AwaitNoTessagesInFlightAsync();
         }

         [PCT] public void the_nontransactional_handler_has_run_again() => OutsideStepHandlingAttemptCount.Must().Be(2);

         [PCT] public void the_receiver_has_handled_each_tommand_once() => Receiver.HandledNumbers.Must().SequenceEqual([2, 3]);
      }
   }
}
