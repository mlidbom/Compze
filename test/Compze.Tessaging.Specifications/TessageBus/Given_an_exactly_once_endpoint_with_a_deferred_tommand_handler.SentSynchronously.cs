using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>The steps sent with the synchronous <see cref="IUnitOfWorkTommandSender.Send"/>: the endpoint's inbox admits each in its<br/>
/// sender's unit of work, with synchronous commands, and handles it in one of its own once the sender has committed, as it does a<br/>
/// step sent with <see cref="IUnitOfWorkTommandSender.SendAsync"/>.</summary>
public abstract partial class Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
{
   ///<summary>Sends <paramref name="stepNumbers"/>' steps synchronously, in order, in one unit of work, which then commits.</summary>
   protected void SendSynchronouslyInOneUnitOfWork(params int[] stepNumbers) =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         _sendingUnitsOfWork.Enqueue(unitOfWork.Id);
         foreach(var stepNumber in stepNumbers)
            SendSynchronously(new DeferredStep(stepNumber), unitOfWork);
      });

   ///<summary>Sends step <paramref name="stepNumber"/> synchronously in a unit of work that then throws, so that it rolls back.</summary>
   protected void SendSynchronouslyInAUnitOfWorkThatRollsBack(int stepNumber)
   {
      try
      {
         _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         {
            SendSynchronously(new DeferredStep(stepNumber), unitOfWork);
            throw new UnitOfWorkRolledBackOnPurposeException();
         });
      }
      catch(UnitOfWorkRolledBackOnPurposeException) {}
   }

   //Registered before the send, so it runs before the hook with which the send makes the step ready to handle at the commit.
   void SendSynchronously(DeferredStep step, IUnitOfWorkResolver unitOfWork)
   {
      unitOfWork.OnCommittedSuccessfully(() => _stepsWhoseSendersCommitted.Enqueue(step.Number));
      unitOfWork.Resolve<IUnitOfWorkTommandSender>().Send(step);
   }

   public class when_a_unit_of_work_sends_it_a_step_synchronously_and_commits : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         SendSynchronouslyInOneUnitOfWork(1);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      [PCT] public void the_handler_handles_the_step() => HandledStepNumbers.Must().SequenceEqual([1]);

      [PCT] public void the_handler_runs_in_a_unit_of_work_other_than_the_senders() => HandlingOf(1).UnitOfWork.Must().NotBe(SendingUnitsOfWork.Single());

      [PCT] public void the_handler_runs_once_the_sender_has_committed() => HandlingOf(1).ItsSenderHadCommitted.Must().BeTrue();
   }

   public class when_a_unit_of_work_sends_it_a_step_synchronously_and_rolls_back_and_another_then_sends_it_a_step_synchronously_and_commits : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         SendSynchronouslyInAUnitOfWorkThatRollsBack(1);
         SendSynchronouslyInOneUnitOfWork(2);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      //Step 1 would be handled before step 2, which its sender sent after it, had it been admitted.
      [PCT] public void the_handler_handles_only_the_step_whose_sender_committed() => HandledStepNumbers.Must().SequenceEqual([2]);
   }

   public class when_five_units_of_work_send_it_a_step_each_synchronously_one_after_another : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         foreach(var stepNumber in Enumerable.Range(1, 5))
            SendSynchronouslyInOneUnitOfWork(stepNumber);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(5, timeout: HandlingTimeout);
      }

      [PCT] public void the_handler_handles_the_steps_in_the_order_their_senders_committed() => HandledStepNumbers.Must().SequenceEqual([1, 2, 3, 4, 5]);
   }
}
