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

///<summary>An exactly-once endpoint, whose inbox runs at most 20 tries of handlings at once, and the steps it sends itself, whose<br/>
/// deferred handler gives up its place in the handling order (<see cref="HandlingOrder.Unordered"/>). Each step is numbered. The first<br/>
/// tries of some steps fail, as each specification says: after its third failed try in a row, a step waits a second to be tried again.</summary>
public abstract class Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   ///<summary>How many tries in a row an inbox makes of a failing tessage's handling before it has the tessage wait to be tried again.</summary>
   const int TriesBeforeTheFirstWait = 3;

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly ConcurrentQueue<int> _handled = new();
   readonly ConcurrentDictionary<int, int> _triesOfEachStep = new();
   int _handlersRunning;
   int _mostHandlersRunningAtOnce;

   protected Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once() => _endpoint = _host.RegisterEndpoint(new TheEndpoint(this));

   ///<summary>Passed through once by each step handled.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   ///<summary>Passed through by each try of a step's handling that fails.</summary>
   IThreadGate FailedTriesGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(FailedTriesGate));

   ///<summary>Whether a try of the handling of step <paramref name="number"/>, its <paramref name="tryNumber"/>th, fails.</summary>
   protected abstract bool TheTryFails(int number, int tryNumber);

   ///<summary>How long the handler of a step takes on a try that doesn't fail: no time by default.</summary>
   protected TimeSpan HowLongATryThatSucceedsTakes { get; set; } = TimeSpan.Zero;

   ///<summary>The numbers of the steps handled, in the order their handlers ended.</summary>
   protected IReadOnlyList<int> HandledNumbers => [.. _handled];

   protected bool AnyStepIsHandled => !_handled.IsEmpty;

   ///<summary>The most handlers that ran at the same time, failing tries included.</summary>
   protected int MostHandlersRunningAtOnce => _mostHandlersRunningAtOnce;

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
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(new StepGivingUpItsPlace(number), CancellationToken.None);
      });

   protected async Task AwaitHandledCountAsync(int count) => await HandledGate.AwaitAsync(it => it.Passed >= count, timeout: HandlingTimeout);

   ///<summary>Completes once <paramref name="steps"/> steps have each failed as many tries in a row as an inbox makes before it has a<br/>
   /// tessage wait: every one of them then waits to be tried again, or is about to.</summary>
   protected async Task AwaitEachOfTheStepsWaitingToBeTriedAgainAsync(int steps) =>
      await FailedTriesGate.AwaitAsync(it => it.Passed >= steps * TriesBeforeTheFirstWait, timeout: HandlingTimeout);

   async Task HandleAsync(StepGivingUpItsPlace step)
   {
      InterlockedMax(ref _mostHandlersRunningAtOnce, Interlocked.Increment(ref _handlersRunning));
      try
      {
         if(TheTryFails(step.Number, _triesOfEachStep.AddOrUpdate(step.Number, 1, (_, tries) => tries + 1)))
         {
            await FailedTriesGate.AwaitPassThroughAsync();
            throw new IntentionalFailureOfATryException(step.Number);
         }

         if(HowLongATryThatSucceedsTakes != TimeSpan.Zero) await Task.Delay(HowLongATryThatSucceedsTakes);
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

   public class when_20_steps_fail_until_another_step_is_handled_and_that_step_is_sent_once_each_of_them_waits_to_be_tried_again
      : Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once
   {
      const int TheOtherStep = 21;

      protected override bool TheTryFails(int number, int tryNumber) => number != TheOtherStep && !AnyStepIsHandled;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendStepsAsync(1.Through(20));
         await AwaitEachOfTheStepsWaitingToBeTriedAgainAsync(steps: 20);
         await SendStepsAsync([TheOtherStep]);
         await AwaitHandledCountAsync(21);
      }

      [PCT] public void the_other_step_is_handled_while_the_20_wait_to_be_tried_again() => HandledNumbers[0].Must().Be(TheOtherStep);

      [PCT] public void the_20_steps_are_handled_once_they_are_tried_again() => HandledNumbers.Order().Must().SequenceEqual(1.Through(21));
   }

   public class when_40_steps_each_fail_3_tries_and_wait_a_second_for_a_fourth_which_takes_300_milliseconds
      : Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once
   {
      protected override bool TheTryFails(int number, int tryNumber) => tryNumber <= TriesBeforeTheFirstWait;

      protected override async Task InitializeAsyncInternal()
      {
         HowLongATryThatSucceedsTakes = TimeSpan.FromMilliseconds(300);
         await base.InitializeAsyncInternal();
         await SendStepsAsync(1.Through(40));
         await AwaitHandledCountAsync(40);
      }

      [PCT] public void all_40_steps_are_handled() => HandledNumbers.Order().Must().SequenceEqual(1.Through(40));

      [PCT] public void no_more_than_20_handlers_ever_run_at_once() => MostHandlersRunningAtOnce.Must().BeLessThanOrEqualTo(20);
   }

   class IntentionalFailureOfATryException(int number) : Exception($"Intentional failure of a try of step {number}'s handling.");

   class TheEndpoint : ExactlyOnceEndpointDeclaration<TheEndpoint>, IEndpointIdentity
   {
      public static string Name => "TriesAtOnceHandlers";
      public static EndpointId Id => new(Guid.Parse("E3A71C59-8D24-4B6F-A0C3-5F9B2D6E4A17"));

      readonly Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once _specification;
      internal TheEndpoint(Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((StepGivingUpItsPlace step, IUnitOfWorkResolver _) => _specification.HandleAsync(step), HandlingOrder.Unordered);
   }
}
