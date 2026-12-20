using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Must;
using Compze.SystemBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>The inbox allows up to 20 concurrent handling attempts. The endpoint sends itself numbered steps with<br/>
/// an unordered deferred handler (<see cref="HandlingOrder.Unordered"/>). After three consecutive failures<br/>
/// a step waits one second before retrying.</summary>
public abstract class Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   ///<summary>Number of immediate handling attempts before the first retry delay.</summary>
   const int HandlingAttemptsBeforeFirstDelay = 3;

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly ConcurrentQueue<int> _handled = new();
   readonly ConcurrentDictionary<int, int> _handlingAttemptsByStep = new();
   int _handlersRunning;
   int _maxConcurrentHandlers;

   protected Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once() => _endpoint = _host.RegisterEndpoint(new TestEndpoint(this));

   ///<summary>Passed through once by each step handled.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   ///<summary>Passed through by each step handling attempt that fails.</summary>
   IThreadGate FailedHandlingAttemptsGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(FailedHandlingAttemptsGate));

   ///<summary>Whether handling attempt <paramref name="attemptNumber"/> for step <paramref name="number"/> fails.</summary>
   protected abstract bool ShouldFailHandlingAttempt(int number, int attemptNumber);

   ///<summary>How long the handler of a step takes on a handling attempt that doesn't fail: no time by default.</summary>
   protected TimeSpan SuccessfulHandlingAttemptDuration { get; set; } = TimeSpan.Zero;

   ///<summary>The numbers of the steps handled, in the order their handlers ended.</summary>
   protected IReadOnlyList<int> HandledNumbers => [.. _handled];

   protected bool HasHandledStep => !_handled.IsEmpty;

   ///<summary>The most handlers that ran at the same time, failed handling attempts included.</summary>
   protected int MaxConcurrentHandlers => _maxConcurrentHandlers;

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   protected async Task SendStepsAsync(IEnumerable<int> numbers) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var number in numbers)
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(new UnorderedStep(number), CancellationToken.None);
      });

   protected async Task AwaitHandledCountAsync(int count) => await HandledGate.AwaitAsync(it => it.Passed >= count, timeout: HandlingTimeout);

   ///<summary>Waits until all <paramref name="steps"/> steps have failed enough times to reach their first retry delay.</summary>
   protected async Task AwaitAllStepsPendingRetryAsync(int steps) =>
      await FailedHandlingAttemptsGate.AwaitAsync(it => it.Passed >= steps * HandlingAttemptsBeforeFirstDelay, timeout: HandlingTimeout);

   async Task HandleAsync(UnorderedStep step)
   {
      InterlockedMax(ref _maxConcurrentHandlers, Interlocked.Increment(ref _handlersRunning));
      try
      {
         if(ShouldFailHandlingAttempt(step.Number, _handlingAttemptsByStep.AddOrUpdate(step.Number, 1, (_, attempts) => attempts + 1)))
         {
            await FailedHandlingAttemptsGate.AwaitPassThroughAsync();
            throw new IntentionalHandlingAttemptFailureException(step.Number);
         }

         if(SuccessfulHandlingAttemptDuration != TimeSpan.Zero) await Task.Delay(SuccessfulHandlingAttemptDuration);
      }
      finally
      {
         Interlocked.Decrement(ref _handlersRunning);
      }

      _handled.Enqueue(step.Number);
      await HandledGate.AwaitPassThroughAsync();
   }

   static void InterlockedMax(ref int target, int value)
   {
      int current;
      do current = Volatile.Read(ref target);
      while(value > current && Interlocked.CompareExchange(ref target, value, current) != current);
   }

   public class when_20_steps_fail_until_another_step_is_handled_and_that_step_is_sent_once_each_of_them_waits_to_be_retried
      : Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once
   {
      const int OtherStep = 21;

      protected override bool ShouldFailHandlingAttempt(int number, int attemptNumber) => number != OtherStep && !HasHandledStep;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendStepsAsync(1.Through(20));
         await AwaitAllStepsPendingRetryAsync(steps: 20);
         await SendStepsAsync([OtherStep]);
         await AwaitHandledCountAsync(21);
      }

      [PCT] public void the_other_step_is_handled_while_the_20_wait_to_be_retried() => HandledNumbers[0].Must().Be(OtherStep);

      [PCT] public void the_20_steps_are_handled_once_they_are_retried() => HandledNumbers.Order().Must().SequenceEqual(1.Through(21));
   }

   public class when_40_steps_each_fail_3_handling_attempts_and_wait_a_second_for_a_fourth_which_takes_300_milliseconds
      : Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once
   {
      protected override bool ShouldFailHandlingAttempt(int number, int attemptNumber) => attemptNumber <= HandlingAttemptsBeforeFirstDelay;

      protected override async Task InitializeAsyncInternal()
      {
         SuccessfulHandlingAttemptDuration = TimeSpan.FromMilliseconds(300);
         await base.InitializeAsyncInternal();
         await SendStepsAsync(1.Through(40));
         await AwaitHandledCountAsync(40);
      }

      [PCT] public void all_40_steps_are_handled() => HandledNumbers.Order().Must().SequenceEqual(1.Through(40));

      [PCT] public void no_more_than_20_handlers_ever_run_at_once() => MaxConcurrentHandlers.Must().BeLessThanOrEqualTo(20);
   }

   class IntentionalHandlingAttemptFailureException(int number) : Exception($"Intentional failure of a handling attempt for step {number}.");

   class TestEndpoint : ExactlyOnceEndpointDeclaration<TestEndpoint>, IEndpointIdentity
   {
      public static string Name => "TriesAtOnceHandlers";
      public static EndpointId Id => new(Guid.Parse("E3A71C59-8D24-4B6F-A0C3-5F9B2D6E4A17"));

      readonly Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once _specification;
      internal TestEndpoint(Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((UnorderedStep step, IUnitOfWorkResolver _) => _specification.HandleAsync(step), HandlingOrder.Unordered);
   }
}
