using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint whose handlers choose their <see cref="HandlingOrder"/>, and another exactly-once endpoint<br/>
/// that sends and publishes to it. Each tessage is numbered in the order the specification sends or publishes it. The handling attempts of<br/>
/// number 1's handling fail, or its handler waits, for as long as the specification says, until another tessage has been handled.</summary>
public abstract class Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly ExactlyOnceEndpoint _otherEndpoint;
   readonly ConcurrentQueue<int> _handled = new();
   int _firstHandlingAttempts;
   long _firstHandlingAttemptStartedAt;

   protected Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling()
   {
      _endpoint = _host.RegisterEndpoint(new TestEndpoint(this));
      _otherEndpoint = _host.RegisterEndpoint(new OtherEndpoint());
   }

   ///<summary>Passed through once by each tessage handled.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   ///<summary>Passed through by each handling attempt for number 1 that fails.</summary>
   IThreadGate FirstTessageFailureGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(FirstTessageFailureGate));

   ///<summary>Passed through by number 1's handler as it begins to wait for another tessage to be handled.</summary>
   IThreadGate FirstHandlerWaitGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(FirstHandlerWaitGate));

   ///<summary>For how long, from its first handling attempt, handling attempts for number 1 fail while no other tessage has been handled:<br/>
   /// not at all by default.</summary>
   protected TimeSpan FirstTessageFailureDuration { get; set; } = TimeSpan.Zero;

   ///<summary>How long number 1's handler waits for another tessage to be handled before it ends: not at all by default.</summary>
   protected WaitTimeout FirstHandlerWaitTimeout { get; set; } = WaitTimeout.Zero;

   ///<summary>The numbers of the tessages handled, in the order their handlers ended.</summary>
   protected IReadOnlyList<int> HandledNumbers => [.. _handled];

   protected int FirstTessageHandlingAttempts => _firstHandlingAttempts;

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   protected async Task SendInUnitOfWorkAsync(params IExactlyOnceTommand[] steps) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var step in steps)
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(step, CancellationToken.None);
      });

   protected async Task SendFromOtherEndpointAsync(params IExactlyOnceTommand[] tommands)
   {
      foreach(var tommand in tommands)
         await _otherEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(tommand);
   }

   protected async Task PublishFromOtherEndpointAsync(params IExactlyOnceTevent[] tevents)
   {
      foreach(var tevent in tevents)
         await _otherEndpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(tevent);
   }

   protected async Task AwaitHandledCountAsync(int count) => await HandledGate.AwaitPassedThroughCountEqualToAsync(count, timeout: HandlingTimeout);

   //Several handling attempts fail at once, so the count may have passed 1 by the time the wait checks the count.
   protected async Task AwaitFirstHandlingFailureAsync() => await FirstTessageFailureGate.AwaitAsync(it => it.Passed >= 1, timeout: HandlingTimeout);

   protected async Task AwaitFirstHandlerWaitAsync() => await FirstHandlerWaitGate.AwaitAsync(it => it.Passed >= 1, timeout: HandlingTimeout);

   async Task HandleAsync(INumberedTessage tessage)
   {
      if(tessage.Number == 1)
      {
         if(Interlocked.Increment(ref _firstHandlingAttempts) == 1) _firstHandlingAttemptStartedAt = Stopwatch.GetTimestamp();
         if(HandledGate.Passed == 0 && Stopwatch.GetElapsedTime(_firstHandlingAttemptStartedAt) < FirstTessageFailureDuration)
         {
            await FirstTessageFailureGate.AwaitPassThroughAsync();
            throw new IntentionalFirstTessageFailureException();
         }
         if(FirstHandlerWaitTimeout != WaitTimeout.Zero)
         {
            await FirstHandlerWaitGate.AwaitPassThroughAsync();
            await HandledGate.TryAwaitPassedThroughCountEqualToAsync(1, FirstHandlerWaitTimeout);
         }
      }

      _handled.Enqueue(tessage.Number);
      await HandledGate.AwaitPassThroughAsync();
   }

   public class when_a_unit_of_work_sends_it_a_step_whose_deferred_handler_is_unordered_and_another_sends_it_a_second_while_the_first_steps_handler_waits_for_another_to_be_handled
      : Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling
   {
      protected override async Task InitializeAsyncInternal()
      {
         FirstHandlerWaitTimeout = HandlingTimeout;
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new UnorderedStep(1));
         await AwaitFirstHandlerWaitAsync();
         await SendInUnitOfWorkAsync(new UnorderedStep(2));
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_second_step_is_handled_while_the_first_steps_handler_waits() =>
         HandledNumbers.Must().SequenceEqual([2, 1]);
   }

   public class when_a_step_whose_deferred_handler_is_unordered_fails_until_another_is_handled_and_a_second_such_step_is_sent_once_its_first_handling_attempt_has_failed
      : Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling
   {
      protected override async Task InitializeAsyncInternal()
      {
         FirstTessageFailureDuration = HandlingTimeout;
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new UnorderedStep(1));
         await AwaitFirstHandlingFailureAsync();
         await SendInUnitOfWorkAsync(new UnorderedStep(2));
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_second_step_is_handled_first() => HandledNumbers.Must().SequenceEqual([2, 1]);

      [PCT] public void the_first_step_is_retried_until_it_is_handled() => FirstTessageHandlingAttempts.Must().BeGreaterThan(1);
   }

   public class when_a_step_whose_deferred_handler_is_ordered_fails_until_another_is_handled_and_a_step_whose_deferred_handler_is_unordered_is_sent_once_its_first_handling_attempt_has_failed
      : Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling
   {
      protected override async Task InitializeAsyncInternal()
      {
         FirstTessageFailureDuration = HandlingTimeout;
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new OrderedStep(1));
         await AwaitFirstHandlingFailureAsync();
         await SendInUnitOfWorkAsync(new UnorderedStep(2));
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_step_whose_handler_is_unordered_is_handled_first() => HandledNumbers.Must().SequenceEqual([2, 1]);
   }

   public class when_a_tommand_from_the_other_endpoint_whose_handler_is_unordered_fails_until_another_is_handled_and_a_second_such_tommand_is_sent_once_its_first_handling_attempt_has_failed
      : Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling
   {
      protected override async Task InitializeAsyncInternal()
      {
         FirstTessageFailureDuration = HandlingTimeout;
         await base.InitializeAsyncInternal();
         await SendFromOtherEndpointAsync(new UnorderedTommand(1));
         await AwaitFirstHandlingFailureAsync();
         await SendFromOtherEndpointAsync(new UnorderedTommand(2));
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_second_tommand_is_handled_first() => HandledNumbers.Must().SequenceEqual([2, 1]);
   }

   public class when_a_tevent_from_the_other_endpoint_whose_handlers_are_all_unordered_fails_until_another_is_handled_and_a_second_such_tevent_is_published_once_its_first_handling_attempt_has_failed
      : Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling
   {
      protected override async Task InitializeAsyncInternal()
      {
         FirstTessageFailureDuration = HandlingTimeout;
         await base.InitializeAsyncInternal();
         await PublishFromOtherEndpointAsync(new UnorderedTevent(1));
         await AwaitFirstHandlingFailureAsync();
         await PublishFromOtherEndpointAsync(new UnorderedTevent(2));
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_second_tevent_is_handled_first() => HandledNumbers.Must().SequenceEqual([2, 1]);
   }

   public class when_a_tevent_from_the_other_endpoint_one_of_whose_handlers_is_ordered_fails_for_a_second_and_a_second_such_tevent_is_published_once_its_first_handling_attempt_has_failed
      : Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling
   {
      protected override async Task InitializeAsyncInternal()
      {
         FirstTessageFailureDuration = TimeSpan.FromSeconds(1);
         await base.InitializeAsyncInternal();
         await PublishFromOtherEndpointAsync(new TeventWithOrderedHandler(1));
         await AwaitFirstHandlingFailureAsync();
         await PublishFromOtherEndpointAsync(new TeventWithOrderedHandler(2));
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_second_tevent_is_handled_once_the_first_has_been() => HandledNumbers.Must().SequenceEqual([1, 2]);
   }

   class IntentionalFirstTessageFailureException() : Exception("Intentional failure of a handling attempt for number 1, while no other tessage has been handled.");

   class OtherEndpoint : ExactlyOnceEndpointDeclaration<OtherEndpoint>, IEndpointIdentity
   {
      public static string Name => "HandlingOrderSender";
      public static EndpointId Id => new(Guid.Parse("4C8E2A17-5B93-4F60-8D21-E7A0C3B59F48"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class TestEndpoint : ExactlyOnceEndpointDeclaration<TestEndpoint>, IEndpointIdentity
   {
      public static string Name => "HandlingOrderHandlers";
      public static EndpointId Id => new(Guid.Parse("B1D7F340-2E86-4A5C-9F17-6C0A8E3D52B9"));

      readonly Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling _specification;
      internal TestEndpoint(Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((UnorderedStep step, IUnitOfWorkResolver _) => _specification.HandleAsync(step), HandlingOrder.Unordered)
         .ForTommand((OrderedStep step, IUnitOfWorkResolver _) => _specification.HandleAsync(step));

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((UnorderedTommand tommand, IUnitOfWorkResolver _) => _specification.HandleAsync(tommand), HandlingOrder.Unordered);

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IRemotableTevent _, IUnitOfWorkResolver _, CancellationToken _) => Task.CompletedTask, HandlingOrder.Unordered);

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IHandlingOrderTevent.Unordered tevent, IUnitOfWorkResolver _) => _specification.HandleAsync(tevent), HandlingOrder.Unordered)
         .ForTevent((IHandlingOrderTevent.WithOrderedHandler tevent, IUnitOfWorkResolver _) => _specification.HandleAsync(tevent), HandlingOrder.Unordered)
         .ForTevent((IHandlingOrderTevent.WithOrderedHandler _, IUnitOfWorkResolver _) => Task.CompletedTask);
   }
}
