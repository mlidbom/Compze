using System.Collections.Concurrent;
using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint whose handler of <see cref="DeferredStep"/> is deferred: it never runs in its sender's unit of<br/>
/// work, since the endpoint's inbox runs it in one of its own once the sender has committed. The handler sends the step's<br/>
/// next step to the endpoint itself while the step says there are steps after it. The endpoint retains its identity and its<br/>
/// pooled database across host rebuilds, so a specification can stop it and start it again.</summary>
public abstract partial class Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   readonly IDependencyInjectionContainer _rootContainer;
   readonly ConcurrentQueue<StepHandlingAttempt> _handlingAttempts = new();
   readonly ConcurrentQueue<HandledStep> _handled = new();
   readonly ConcurrentQueue<int> _committedStepSends = new();
   readonly ConcurrentQueue<int> _cancelledStepNumbers = new();
   readonly ConcurrentQueue<UnitOfWorkId> _sendingUnitsOfWork = new();
   TestingEndpointHost? _host;
   ExactlyOnceEndpoint _endpoint = null!;
   ExactlyOnceEndpoint? _otherEndpoint;

   protected Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler() =>
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                              .Build();

   ///<summary>Passed through once by each step handling attempt, failed or not.</summary>
   protected IThreadGate HandlingAttemptsGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandlingAttemptsGate));

   ///<summary>Passed through once by each step handled.</summary>
   protected IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   ///<summary>Whether the first handling attempt for step 1 fails.</summary>
   protected bool FailFirstStepHandlingAttempt { get; set; }

   ///<summary>Whether the first handling attempt for step 1 waits for the cancellation token to be canceled, and gives<br/>
   /// up then; it fails if the token isn't cancelled within a minute.</summary>
   protected bool BlockFirstStepHandlingAttemptUntilCancellation { get; set; }

   ///<summary>Whether the host runs another exactly-once endpoint, with no handlers, beside the one with the deferred handler.</summary>
   protected bool HasSecondEndpoint { get; set; }

   protected IReadOnlyList<int> HandledStepNumbers => [.. _handled.Select(it => it.Number)];
   protected HandledStep GetHandledStep(int stepNumber) => _handled.Single(it => it.Number == stepNumber);
   protected IReadOnlyList<HandledStep> Handled => [.. _handled];
   protected IReadOnlyList<StepHandlingAttempt> GetStepHandlingAttempts(int stepNumber) => [.. _handlingAttempts.Where(it => it.StepNumber == stepNumber)];
   protected IReadOnlyList<int> CancelledStepNumbers => [.. _cancelledStepNumbers];

   ///<summary>The units of work that sent steps from outside the endpoint's handlers, in the order they sent them.</summary>
   protected IReadOnlyList<UnitOfWorkId> SendingUnitsOfWork => [.. _sendingUnitsOfWork];

   ///<summary>Builds a host of the endpoint over its database and starts it.</summary>
   protected async Task BuildAndStartHostAsync()
   {
      BuildHost();
      await StartHostAndAwaitDiscoveryAsync();
   }

   ///<summary>Builds a host of the endpoint over its database, without starting it.</summary>
   protected void BuildHost()
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      _endpoint = _host.RegisterEndpoint(new TestEndpoint(this));
      if(HasSecondEndpoint) _otherEndpoint = _host.RegisterEndpoint(new OtherEndpoint());
   }

   ///<summary>Starts the host <see cref="BuildHost"/> built, and waits for its endpoints to discover each other.</summary>
   protected async Task StartHostAndAwaitDiscoveryAsync()
   {
      await _host!.StartAsync();
      if(HasSecondEndpoint) await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task InitializeAsyncInternal() => await BuildAndStartHostAsync();

   ///<summary>Sends <paramref name="stepNumbers"/>' steps, in order, in one unit of work, which then commits.</summary>
   protected async Task SendInUnitOfWorkAsync(params int[] stepNumbers) =>
      await ExecuteInEndpointUnitOfWorkAsync(async unitOfWork =>
      {
         _sendingUnitsOfWork.Enqueue(unitOfWork.Id);
         foreach(var stepNumber in stepNumbers)
            await SendAsync(new DeferredStep(stepNumber), unitOfWork, CancellationToken.None);
      });

   ///<summary>Sends a step with <paramref name="subsequentStepCount"/> steps after it, in a unit of work that then commits.</summary>
   protected async Task SendStepSequenceAsync(int subsequentStepCount) =>
      await ExecuteInEndpointUnitOfWorkAsync(async unitOfWork =>
      {
         _sendingUnitsOfWork.Enqueue(unitOfWork.Id);
         await SendAsync(new DeferredStep(1, subsequentStepCount), unitOfWork, CancellationToken.None);
      });

   ///<summary>Sends step <paramref name="stepNumber"/> from the other endpoint (<see cref="HasSecondEndpoint"/>).</summary>
   protected async Task SendFromOtherEndpointAsync(int stepNumber) =>
      await _otherEndpoint!.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new DeferredStep(stepNumber));

   ///<summary>Sends step <paramref name="stepNumber"/> in a unit of work that then throws, so that it rolls back.</summary>
   protected async Task SendInRolledBackUnitOfWorkAsync(int stepNumber)
   {
      try
      {
         await ExecuteInEndpointUnitOfWorkAsync(async unitOfWork =>
         {
            await SendAsync(new DeferredStep(stepNumber), unitOfWork, CancellationToken.None);
            throw new IntentionalUnitOfWorkRollbackException();
         });
      }
      catch(IntentionalUnitOfWorkRollbackException) {}
   }

   ///<summary>Stops the endpoint, its stop's drain ended by <paramref name="cancellationToken"/>: see <see cref="IEndpoint.StopAsync"/>.</summary>
   protected async Task StopEndpointAsync(CancellationToken cancellationToken) => await _endpoint.StopAsync(cancellationToken);

   ///<summary>Disposes the host without waiting for all tessages in flight to complete, for a specification that stops the endpoint<br/>
   /// while a step is still being handled.</summary>
   protected async Task DisposeHostWithoutAwaitingTessagesInFlightAsync()
   {
      var host = _host!;
      _host = null;
      await host.DisposeWithoutAwaitingTessagesInFlightAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_host != null) await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   async Task ExecuteInEndpointUnitOfWorkAsync(Func<IUnitOfWorkResolver, Task> work) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(work);

   //Registered before the send, so it runs before the hook with which the send makes the step ready to handle at the commit.
   async Task SendAsync(DeferredStep step, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken)
   {
      unitOfWork.OnCommittedSuccessfully(() => _committedStepSends.Enqueue(step.Number));
      await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(step, cancellationToken);
   }

   async Task HandleAsync(DeferredStep step, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken)
   {
      //The endpoint handles one step at a time, so no other handling attempt runs while this one counts.
      var attemptNumber = _handlingAttempts.Count(it => it.StepNumber == step.Number) + 1;
      var stepAttempt = new StepHandlingAttempt(step.Number, attemptNumber);
      _handlingAttempts.Enqueue(stepAttempt);
      await HandlingAttemptsGate.AwaitPassThroughAsync(CancellationToken.None);

      if(step.Number == 1 && attemptNumber == 1)
      {
         if(BlockFirstStepHandlingAttemptUntilCancellation) await AwaitCancellationAsync(stepAttempt, cancellationToken);
         if(FailFirstStepHandlingAttempt) throw new IntentionalStepFailureException(step.Number);
      }

      var senderHadCommitted = _committedStepSends.Contains(step.Number);
      if(step.StepsAfterIt > 0) await SendAsync(new DeferredStep(step.Number + 1, step.StepsAfterIt - 1), unitOfWork, cancellationToken);

      _handled.Enqueue(new HandledStep(step.Number, unitOfWork.Id, senderHadCommitted));
      await HandledGate.AwaitPassThroughAsync(CancellationToken.None);
   }

   async Task AwaitCancellationAsync(StepHandlingAttempt stepAttempt, CancellationToken cancellationToken)
   {
      try
      {
         await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
      }
      catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
      {
         _cancelledStepNumbers.Enqueue(stepAttempt.StepNumber);
         throw;
      }
      throw new TimeoutException($"The token passed to handling attempt {stepAttempt.AttemptNumber} of step {stepAttempt.StepNumber} was not cancelled within a minute.");
   }

   public class when_a_unit_of_work_sends_it_a_step_and_commits : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(1);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      [PCT] public void the_handler_handles_the_step() => HandledStepNumbers.Must().SequenceEqual([1]);

      [PCT] public void the_handler_runs_in_a_unit_of_work_other_than_the_senders() => GetHandledStep(1).UnitOfWork.Must().NotBe(SendingUnitsOfWork.Single());

      [PCT] public void the_handler_runs_once_the_sender_has_committed() => GetHandledStep(1).SenderHadCommitted.Must().BeTrue();
   }

   public class when_a_unit_of_work_sends_it_a_step_and_rolls_back_and_another_then_sends_it_a_step_and_commits : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendInRolledBackUnitOfWorkAsync(1);
         await SendInUnitOfWorkAsync(2);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      //Step 1 would be handled before step 2, which its sender sent after it, had it been admitted.
      [PCT] public void the_handler_handles_only_the_step_whose_sender_committed() => HandledStepNumbers.Must().SequenceEqual([2]);
   }

   public class when_a_unit_of_work_sends_it_a_step_while_another_that_sent_it_one_has_yet_to_commit : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await ExecuteInEndpointUnitOfWorkAsync(async first =>
         {
            await SendAsync(new DeferredStep(1), first, CancellationToken.None);
            using var separateTransaction = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
            await _endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new DeferredStep(2)).WaitAsync(TimeSpan.FromSeconds(10));
         });
         await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: HandlingTimeout);
      }

      [PCT] public void the_handler_handles_the_steps_in_the_order_their_senders_committed() => HandledStepNumbers.Must().SequenceEqual([2, 1]);
   }

   public class when_a_unit_of_work_sends_it_a_step_with_a_cancelled_token_and_another_then_sends_it_a_step : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      OperationCanceledException? _cancellation;
      readonly CancellationToken _cancelledToken = new(canceled: true);

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         try { await _endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new DeferredStep(1), _cancelledToken); }
         catch(OperationCanceledException cancellation) { _cancellation = cancellation; }
         await SendInUnitOfWorkAsync(2);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      [PCT] public void the_send_throws_with_the_cancelled_token() => _cancellation._assert().NotNull().CancellationToken.Must().Be(_cancelledToken);

      [PCT] public void the_handler_handles_only_the_step_of_the_send_that_was_not_cancelled() => HandledStepNumbers.Must().SequenceEqual([2]);
   }

   public class when_five_units_of_work_send_it_a_step_each_one_after_another : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         foreach(var stepNumber in Enumerable.Range(1, 5))
            await SendInUnitOfWorkAsync(stepNumber);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(5, timeout: HandlingTimeout);
      }

      [PCT] public void the_handler_handles_the_steps_in_the_order_their_senders_committed() => HandledStepNumbers.Must().SequenceEqual([1, 2, 3, 4, 5]);
   }

   public class when_one_unit_of_work_sends_it_three_steps : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(1, 2, 3);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(3, timeout: HandlingTimeout);
      }

      [PCT] public void the_handler_handles_the_steps_in_the_order_they_were_sent() => HandledStepNumbers.Must().SequenceEqual([1, 2, 3]);

      [PCT] public void the_handler_handles_each_step_in_a_unit_of_work_of_its_own() =>
         Handled.Select(it => it.UnitOfWork).Must().Satisfy(unitsOfWork => unitsOfWork.Distinct().Count() == 3);
   }

   public class when_a_unit_of_work_sends_it_a_step_whose_handler_sends_the_next_until_the_third : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendStepSequenceAsync(subsequentStepCount: 2);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(3, timeout: HandlingTimeout);
      }

      [PCT] public void the_handler_handles_the_three_steps_in_order() => HandledStepNumbers.Must().SequenceEqual([1, 2, 3]);

      [PCT] public void the_handler_handles_each_step_in_a_unit_of_work_of_its_own() =>
         Handled.Select(it => it.UnitOfWork).Must().Satisfy(unitsOfWork => unitsOfWork.Distinct().Count() == 3);

      [PCT] public void the_handler_handles_each_step_once_the_handling_of_the_step_before_it_has_committed() =>
         Handled.Must().Satisfy(steps => steps.All(it => it.SenderHadCommitted));
   }

   public class when_another_endpoint_sends_it_a_step : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         HasSecondEndpoint = true;
         await base.InitializeAsyncInternal();
         await SendFromOtherEndpointAsync(1);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      [PCT] public void the_handler_handles_the_step() => HandledStepNumbers.Must().SequenceEqual([1]);
   }

   public class when_a_unit_of_work_sends_it_a_step_before_it_has_started : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      string _sendRejectionReason = "";

      protected override async Task InitializeAsyncInternal()
      {
         BuildHost();
         _sendRejectionReason = (await InvokingAsync(async () => await SendInUnitOfWorkAsync(1)).Must().ThrowAsync<InvalidOperationException>()).Which.Message;
         await StartHostAndAwaitDiscoveryAsync();
      }

      [PCT] public void the_send_is_rejected_since_the_endpoint_has_not_yet_started() => _sendRejectionReason.Must().Contain("before it had started");
   }

   public class when_the_first_handling_attempt_for_a_step_fails : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         FailFirstStepHandlingAttempt = true;
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(1);
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      //The send above returned without throwing: the sender never sees the handler fail.
      [PCT] public void the_handler_makes_two_handling_attempts() => GetStepHandlingAttempts(1).Count.Must().Be(2);

      [PCT] public void the_handler_handles_the_step() => HandledStepNumbers.Must().SequenceEqual([1]);
   }

   public class when_the_endpoint_stops_with_a_cancelled_token_while_a_steps_handler_runs_and_starts_again : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      protected override async Task InitializeAsyncInternal()
      {
         BlockFirstStepHandlingAttemptUntilCancellation = true;
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(1);
         await HandlingAttemptsGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);

         await StopEndpointAsync(new CancellationToken(canceled: true));
         await DisposeHostWithoutAwaitingTessagesInFlightAsync();

         await BuildAndStartHostAsync();
         await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);
      }

      [PCT] public void the_running_handling_attempt_is_cancelled() => CancelledStepNumbers.Must().SequenceEqual([1]);

      [PCT] public void the_endpoints_next_process_handles_the_step() => HandledStepNumbers.Must().SequenceEqual([1]);
   }

   public class when_it_is_stopped_with_a_cancelled_token_while_a_unit_of_work_the_application_runs_itself_has_sent_it_a_step_and_not_ended : Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler
   {
      readonly TaskCompletionSource _unitOfWorkRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
      string _stopException = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var stepSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
         var unitOfWork = ExecuteInEndpointUnitOfWorkAsync(async it =>
         {
            await SendAsync(new DeferredStep(1), it, CancellationToken.None);
            stepSent.SetResult();
            await _unitOfWorkRelease.Task;
         });
         await stepSent.Task.WaitAsync(TimeSpan.FromSeconds(30));

         _stopException = (await InvokingAsync(() => StopEndpointAsync(new CancellationToken(canceled: true))).Must().ThrowAsync<TimeoutException>()).Which.Message;

         _unitOfWorkRelease.SetResult();
         await unitOfWork;
         await AwaitShutdownAfterTimeoutAsync();
         await DisposeHostWithoutAwaitingTessagesInFlightAsync();

         async Task AwaitShutdownAfterTimeoutAsync() =>
            (await InvokingAsync(() => _endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(30))).Must().ThrowAsync<TimeoutException>()).Which.Message.Must().Contain("after forced stop");
      }

      [PCT] public void the_stops_timeout_names_the_step_the_unit_of_work_sent() => _stopException.Must().Contain($"one that sent the tommand {typeof(DeferredStep).FullName}");

      [PCT] public void and_says_to_stop_that_work_or_wait_for_it_to_end_before_stopping_the_endpoint() =>
         _stopException.Must().Contain("Stop that work, or wait for it to end, before stopping the endpoint");
   }

   ///<summary>One handling attempt for a step.</summary>
   protected class StepHandlingAttempt(int stepNumber, int attemptNumber)
   {
      public int StepNumber { get; } = stepNumber;
      public int AttemptNumber { get; } = attemptNumber;
   }

   ///<summary>A step's handler completing: in which unit of work, and whether the unit of work that sent the step had committed<br/>
   /// when the handler began.</summary>
   protected class HandledStep(int number, UnitOfWorkId unitOfWork, bool senderHadCommitted)
   {
      public int Number { get; } = number;
      public UnitOfWorkId UnitOfWork { get; } = unitOfWork;
      public bool SenderHadCommitted { get; } = senderHadCommitted;
   }

   class IntentionalUnitOfWorkRollbackException() : Exception("The specification rolls this unit of work back on purpose.");

   class IntentionalStepFailureException(int stepNumber) : Exception($"Intentional failure of the first handling attempt for step {stepNumber}");

   class OtherEndpoint : ExactlyOnceEndpointDeclaration<OtherEndpoint>, IEndpointIdentity
   {
      public static string Name => "DeferredStepSender";
      public static EndpointId Id => new(Guid.Parse("2D7B4E90-6A13-4C58-9F21-B3E05C8A7D14"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class TestEndpoint : ExactlyOnceEndpointDeclaration<TestEndpoint>, IEndpointIdentity
   {
      public static string Name => "DeferredHandlers";
      public static EndpointId Id => new(Guid.Parse("9E3C5A71-2B84-4D6F-A0C9-58E17B23D4F6"));

      readonly Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler _specification;
      internal TestEndpoint(Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand<DeferredStep>(_specification.HandleAsync);
   }
}
