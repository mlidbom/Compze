using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The caller's token reaches a strictly-local handler, through <see cref="IIndependentLocalTypermediaNavigator"/> and<br/>
/// <see cref="ILocalTypermediaNavigatorSession"/>, and a cancelled call commits nothing its handler did.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public class with_strictly_local_handlers_that_wait_for_the_token_of_their_call : Given_a_container_composing_a_LocalTessagingEngine
   {
      static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
      readonly TaskCompletionSource _aHandlerWasEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly TaskCompletionSource<TransactionStatus> _howTheTommandHandlersUnitOfWorkEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
      readonly TaskCompletionSource _releaseOfATommandHandlerIgnoringTheToken = new(TaskCreationOptions.RunContinuationsAsynchronously);
      bool _theTommandHandlerIgnoresTheToken;

      public with_strictly_local_handlers_that_wait_for_the_token_of_their_call() =>
         ComposeContainerWithEngine(engine => engine.RegisterTypermediaHandlers(handle =>
         {
            handle.Tueries.ForTuery(async (MyStrictlyLocalGreetingTuery _, IScopeResolver _, CancellationToken cancellationToken) =>
            {
               _aHandlerWasEntered.SetResult();
               await Task.Delay(Timeout.Infinite, cancellationToken);
               return new MyGreeting();
            });
            handle.Tommands.ForTommand(async (MyStrictlyLocalRegisterGreeterTommand _, IUnitOfWorkResolver _, CancellationToken cancellationToken) =>
            {
               Transaction.Current!.TransactionCompleted += (_, completed) => _howTheTommandHandlersUnitOfWorkEnded.TrySetResult(completed.Transaction!.TransactionInformation.Status);
               _aHandlerWasEntered.SetResult();
               await (_theTommandHandlerIgnoresTheToken ? _releaseOfATommandHandlerIgnoringTheToken.Task : Task.Delay(Timeout.Infinite, cancellationToken));
            });
         }));

      IIndependentLocalTypermediaNavigator Navigator => Container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>();

      [PCT] public async Task an_independent_tommand_cancelled_while_its_handler_waits_ends_cancelled_and_its_unit_of_work_rolls_back()
      {
         using var cancellation = new CancellationTokenSource();
         var call = Navigator.ExecuteAsync(new MyStrictlyLocalRegisterGreeterTommand { Name = "Greta" }, cancellation.Token);
         await _aHandlerWasEntered.Task.WaitAsync(Patience);
         await cancellation.CancelAsync();
         new { Call = await StatusOnceEndedAsync(call), UnitOfWork = await _howTheTommandHandlersUnitOfWorkEnded.Task.WaitAsync(Patience) }
           .Must().DeepEqual(new { Call = TaskStatus.Canceled, UnitOfWork = TransactionStatus.Aborted });
      }

      [PCT] public async Task an_independent_tommand_whose_handler_ignores_the_token_and_returns_after_its_caller_cancelled_ends_cancelled_and_its_unit_of_work_rolls_back()
      {
         _theTommandHandlerIgnoresTheToken = true;
         using var cancellation = new CancellationTokenSource();
         var call = Navigator.ExecuteAsync(new MyStrictlyLocalRegisterGreeterTommand { Name = "Greta" }, cancellation.Token);
         await _aHandlerWasEntered.Task.WaitAsync(Patience);
         await cancellation.CancelAsync();
         _releaseOfATommandHandlerIgnoringTheToken.SetResult();
         new { Call = await StatusOnceEndedAsync(call), UnitOfWork = await _howTheTommandHandlersUnitOfWorkEnded.Task.WaitAsync(Patience) }
           .Must().DeepEqual(new { Call = TaskStatus.Canceled, UnitOfWork = TransactionStatus.Aborted });
      }

      [PCT] public async Task an_independent_tuery_cancelled_while_its_handler_waits_ends_cancelled()
      {
         using var cancellation = new CancellationTokenSource();
         var call = Navigator.ExecuteAsync(new MyStrictlyLocalGreetingTuery { Name = "World" }, cancellation.Token);
         await _aHandlerWasEntered.Task.WaitAsync(Patience);
         await cancellation.CancelAsync();
         (await StatusOnceEndedAsync(call)).Must().Be(TaskStatus.Canceled);
      }

      [PCT] public async Task a_tommand_navigated_in_the_callers_unit_of_work_ends_cancelled_there_when_the_caller_cancels_and_the_callers_unit_of_work_rolls_back()
      {
         using var cancellation = new CancellationTokenSource();
         Task call = Task.CompletedTask;
         var callersUnitOfWork = Container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
         {
            call = unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().ExecuteAsync(new MyStrictlyLocalRegisterGreeterTommand { Name = "Greta" }, cancellation.Token);
            await _aHandlerWasEntered.Task.WaitAsync(Patience);
            await cancellation.CancelAsync();
            await call;
         });
         await StatusOnceEndedAsync(callersUnitOfWork);
         new { Call = call.Status, UnitOfWork = await _howTheTommandHandlersUnitOfWorkEnded.Task.WaitAsync(Patience) }
           .Must().DeepEqual(new { Call = TaskStatus.Canceled, UnitOfWork = TransactionStatus.Aborted });
      }

      [PCT] public async Task a_call_whose_token_is_already_cancelled_ends_cancelled_without_running_its_handler()
      {
         var call = Navigator.ExecuteAsync(new MyStrictlyLocalRegisterGreeterTommand { Name = "Greta" }, new CancellationToken(canceled: true));
         new { Call = await StatusOnceEndedAsync(call), HandlerEntered = _aHandlerWasEntered.Task.IsCompleted }
           .Must().DeepEqual(new { Call = TaskStatus.Canceled, HandlerEntered = false });
      }

      ///<summary>The status of <paramref name="call"/> once it has ended, or <see cref="Patience"/> later: it shows a call still<br/>
      /// running as well as one that ended.</summary>
      static async Task<TaskStatus> StatusOnceEndedAsync(Task call)
      {
         try { await call.WaitAsync(Patience); }
         catch(Exception exception) when(exception is OperationCanceledException or TimeoutException) {}
         return call.Status;
      }
   }
}
