using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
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

///<summary>An exactly-once endpoint that partitions its handling order by key: its ordering partitioner names a<br/>
/// <see cref="KeyedStep"/>'s ordering partition by the step's key, and returns null for a step with no key, and every other tessage.<br/>
/// Steps reach it from units of work of its own, and from another exactly-once endpoint. The specification can hold a step's<br/>
/// handler until it releases it, and fail the step's handling attempts until it lets them succeed. The partitioner throws about<br/>
/// a step of one key.</summary>
public abstract class Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   ///<summary>The key the endpoint's ordering partitioner throws about.</summary>
   const string PartitionerFailureKey = "the partitioner throws";

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly ExactlyOnceEndpoint _otherEndpoint;
   readonly ConcurrentQueue<int> _handled = new();
   readonly ConcurrentDictionary<int, int> _handlingAttempts = new();
   readonly ConcurrentDictionary<int, bool> _blockedHandlerNumbers = new();
   readonly ConcurrentDictionary<int, bool> _failingStepNumbers = new();
   readonly ConcurrentQueue<IAtLeastOnceTessage> _partitionerInputs = new();

   protected Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key()
   {
      _endpoint = _host.RegisterEndpoint(new TestEndpoint(this));
      _otherEndpoint = _host.RegisterEndpoint(new OtherEndpoint());
   }

   ///<summary>Passed through once by each step handled.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   ///<summary>Closed until the specification releases the blocked handlers: a held step's handler waits in it.</summary>
   IThreadGate BlockedHandlersGate { get; } = IThreadGate.NewClosed(HandlingTimeout, nameof(BlockedHandlersGate));

   ///<summary>Passed through by each handling attempt that fails.</summary>
   IThreadGate FailedHandlingAttemptsGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(FailedHandlingAttemptsGate));

   ///<summary>The endpoint's retry policy: it gives up after 5 minutes unless a specification says otherwise.</summary>
   protected virtual RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.FromMinutes(5));

   ///<summary>The numbers of the steps handled, in the order their handlers ended.</summary>
   protected IReadOnlyList<int> HandledNumbers => [.. _handled];

   protected int GetHandlingAttemptCount(int number) => _handlingAttempts.GetValueOrDefault(number);

   protected IReadOnlyList<Type> PartitionerInputTypes => [.. _partitionerInputs.Select(it => it.GetType())];

   protected IReadOnlyList<int> PartitionerInputStepNumbers => [.. _partitionerInputs.OfType<INumberedTessage>().Select(it => it.Number)];

   protected TestingEndpointHost Host => _host;

   protected IEndpoint Endpoint => _endpoint;

   protected void BlockHandler(int number) => _blockedHandlerNumbers[number] = true;

   protected void ReleaseBlockedHandlers() => BlockedHandlersGate.Open();

   protected void FailHandlingAttempts(int number) => _failingStepNumbers[number] = true;

   protected void AllowSuccessfulHandling(int number) => _failingStepNumbers.TryRemove(number, out _);

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   ///<summary>Sends <paramref name="steps"/> to the endpoint itself, in order, in one unit of work, which then commits.</summary>
   protected async Task SendInUnitOfWorkAsync(params IExactlyOnceTommand[] steps) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var step in steps)
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(step, CancellationToken.None);
      });

   protected async Task SendFromOtherEndpointAsync(params IExactlyOnceTommand[] steps)
   {
      foreach(var step in steps)
         await _otherEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(step);
   }

   protected async Task AwaitHandledCountAsync(int count) => await HandledGate.AwaitPassedThroughCountEqualToAsync(count, timeout: HandlingTimeout);

   protected async Task AwaitBlockedHandlerAsync() => await BlockedHandlersGate.AwaitQueueLengthEqualToAsync(1, timeout: HandlingTimeout);

   //Several handling attempts can fail before the wait checks the count.
   protected async Task AwaitFailedHandlingAttemptAsync() => await FailedHandlingAttemptsGate.AwaitAsync(it => it.Passed >= 1, timeout: HandlingTimeout);

   OrderingPartitionId? GetOrderingPartition(IAtLeastOnceTessage tessage)
   {
      _partitionerInputs.Enqueue(tessage);
      return tessage switch
      {
         KeyedStep { Key: PartitionerFailureKey } => throw new IntentionalPartitionerFailureException(),
         KeyedStep { Key: {} key }                          => OrderingPartitionId.FromName(key),
         _                                                  => null
      };
   }

   async Task HandleAsync(INumberedTessage step)
   {
      _handlingAttempts.AddOrUpdate(step.Number, 1, (_, attempts) => attempts + 1);
      if(_blockedHandlerNumbers.ContainsKey(step.Number)) await BlockedHandlersGate.AwaitPassThroughAsync();
      if(_failingStepNumbers.ContainsKey(step.Number))
      {
         await FailedHandlingAttemptsGate.AwaitPassThroughAsync();
         throw new IntentionalHandlingAttemptFailureException(step.Number);
      }

      _handled.Enqueue(step.Number);
      await HandledGate.AwaitPassThroughAsync();
   }

   public class when_a_steps_handler_is_held_and_a_step_of_its_key_and_one_of_another_key_are_sent_after_it
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      IReadOnlyList<int> _handledWhileFirstBlocked = [];

      protected override async Task InitializeAsyncInternal()
      {
         BlockHandler(1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedStep(1, "A"));
         await AwaitBlockedHandlerAsync();
         await SendFromOtherEndpointAsync(new KeyedStep(2, "A"));
         await SendInUnitOfWorkAsync(new KeyedStep(3, "B"));
         await AwaitHandledCountAsync(1);
         _handledWhileFirstBlocked = HandledNumbers;
         ReleaseBlockedHandlers();
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void the_step_of_the_other_key_is_handled_while_the_first_steps_handler_is_held() =>
         _handledWhileFirstBlocked.Must().SequenceEqual([3]);

      [PCT] public void the_step_of_the_first_key_from_the_other_endpoint_is_handled_once_the_first_step_has_been() =>
         HandledNumbers.Must().SequenceEqual([3, 1, 2]);
   }

   public class when_a_steps_handling_attempts_fail_and_a_step_of_its_key_and_one_of_another_key_are_sent_after_its_first_handling_attempt_has_failed
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      IReadOnlyList<int> _handledDuringFirstStepFailures = [];

      protected override async Task InitializeAsyncInternal()
      {
         FailHandlingAttempts(1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedStep(1, "A"));
         await AwaitFailedHandlingAttemptAsync();
         await SendInUnitOfWorkAsync(new KeyedStep(2, "A"), new KeyedStep(3, "B"));
         await AwaitHandledCountAsync(1);
         _handledDuringFirstStepFailures = HandledNumbers;
         AllowSuccessfulHandling(1);
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void the_step_of_the_other_key_is_handled_while_the_first_steps_handling_attempts_fail() =>
         _handledDuringFirstStepFailures.Must().SequenceEqual([3]);

      [PCT] public void the_second_step_of_the_first_key_is_handled_once_the_first_step_has_been() =>
         HandledNumbers.Must().SequenceEqual([3, 1, 2]);

      [PCT] public void the_first_step_is_retried_until_it_is_handled() => GetHandlingAttemptCount(1).Must().BeGreaterThan(1);
   }

   public class when_a_steps_handler_is_held_and_a_step_with_no_key_and_then_one_of_another_key_are_sent_after_it
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      IReadOnlyList<int> _handledWhileFirstBlocked = [];

      protected override async Task InitializeAsyncInternal()
      {
         BlockHandler(1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedStep(1, "A"));
         await AwaitBlockedHandlerAsync();
         await SendInUnitOfWorkAsync(new KeyedStep(2, key: null), new KeyedStep(3, "B"), new UnorderedStep(4));
         await AwaitHandledCountAsync(1);
         _handledWhileFirstBlocked = HandledNumbers;
         ReleaseBlockedHandlers();
         await AwaitHandledCountAsync(4);
      }

      [PCT] public void only_a_step_that_is_unordered_is_handled_while_the_first_steps_handler_is_held() =>
         _handledWhileFirstBlocked.Must().SequenceEqual([4]);

      [PCT] public void the_step_with_no_key_is_handled_after_the_first_and_the_step_of_the_other_key_after_it() =>
         HandledNumbers.Must().SequenceEqual([4, 1, 2, 3]);
   }

   public class when_a_steps_handling_attempts_keep_failing_and_the_endpoint_gives_up_on_it_at_once_and_a_step_of_its_key_is_sent_after_it
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      EndpointHandlingFailure _failure = null!;

      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);

      protected override async Task InitializeAsyncInternal()
      {
         FailHandlingAttempts(1);
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new KeyedStep(1, "A"), new KeyedStep(2, "A"));
         _failure = await Host.AwaitHandlingFailureAsync<KeyedStep>();
         await AwaitHandledCountAsync(1);
      }

      [PCT] public void the_first_step_is_marked_failed() => _failure.Exception.Must().BeExactType<IntentionalHandlingAttemptFailureException>();

      [PCT] public void the_step_of_its_key_after_it_is_handled() => HandledNumbers.Must().SequenceEqual([2]);
   }

   public class when_the_other_endpoint_sends_a_step_the_partitioner_throws_about
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      AggregateException _fatalStop = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendFromOtherEndpointAsync(new KeyedStep(1, PartitionerFailureKey));
         _fatalStop = await Host.AwaitFatalStopAsync(Endpoint);
      }

      //The other endpoint holds what it sent the stopped endpoint, so the endpoints still have tessages in flight.
      protected override async Task DisposeAsyncInternal() => await Host.DisposeWithoutAwaitingTessagesInFlightAsync();

      [PCT] public void the_endpoint_stops_on_a_fatal_failure_caused_by_what_the_partitioner_threw() =>
         _fatalStop.InnerExceptions[0].InnerException.Must().BeExactType<IntentionalPartitionerFailureException>();

      [PCT] public void the_steps_handler_never_runs() => GetHandlingAttemptCount(1).Must().Be(0);
   }

   public class when_the_endpoint_sends_itself_a_step_the_partitioner_throws_about
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      Task _sending = null!;
      AggregateException _fatalStop = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _sending = SendInUnitOfWorkAsync(new KeyedStep(1, PartitionerFailureKey));
         await _sending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
         _fatalStop = await Host.AwaitFatalStopAsync(Endpoint);
      }

      //A stopped endpoint still has tessages in flight.
      protected override async Task DisposeAsyncInternal() => await Host.DisposeWithoutAwaitingTessagesInFlightAsync();

      [PCT] public void the_unit_of_work_that_sends_it_fails() => _sending.IsFaulted.Must().BeTrue();

      [PCT] public void the_endpoint_stops_on_a_fatal_failure_caused_by_what_the_partitioner_threw() =>
         _fatalStop.InnerExceptions[0].InnerException.Must().BeExactType<IntentionalPartitionerFailureException>();

      [PCT] public void the_steps_handler_never_runs() => GetHandlingAttemptCount(1).Must().Be(0);
   }

   public class when_the_other_endpoint_sends_a_step_whose_body_the_endpoint_cant_read_and_a_step_of_its_key_after_it
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      EndpointHandlingFailure _failure = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendFromOtherEndpointAsync(KeyedStep.CreateUndeserializable(1, "A"), new KeyedStep(2, "A"));
         _failure = await Host.AwaitHandlingFailureAsync<KeyedStep>();
         await AwaitHandledCountAsync(1);
      }

      [PCT] public void the_partitioner_is_called_only_for_the_step_after_it() => PartitionerInputStepNumbers.Must().SequenceEqual([2]);

      [PCT] public void the_step_is_marked_failed_with_the_failure_of_its_deserialization() =>
         _failure.Exception.Must().BeExactType<IntentionalDeserializationFailureException>();

      [PCT] public void its_handler_never_runs() => GetHandlingAttemptCount(1).Must().Be(0);

      [PCT] public void the_step_of_its_key_after_it_is_handled() => HandledNumbers.Must().SequenceEqual([2]);
   }

   public class when_a_step_that_is_unordered_and_a_keyed_step_are_sent
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new UnorderedStep(1), new KeyedStep(2, "A"));
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_partitioner_is_called_only_for_the_keyed_step() =>
         PartitionerInputTypes.Must().SequenceEqual([typeof(KeyedStep)]);
   }

   class IntentionalHandlingAttemptFailureException(int number) : Exception($"Intentional failure of a handling attempt for step {number}.");

   class IntentionalPartitionerFailureException() : Exception("The endpoint's ordering partitioner intentionally failed to name a step's partition.");

   class OtherEndpoint : ExactlyOnceEndpointDeclaration<OtherEndpoint>, IEndpointIdentity
   {
      public static string Name => "OrderingPartitionsSender";
      public static EndpointId Id => new(Guid.Parse("6E2B9F31-0C47-4D8A-B5E3-91F7A2C0D468"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class TestEndpoint : ExactlyOnceEndpointDeclaration<TestEndpoint>, IEndpointIdentity
   {
      public static string Name => "OrderingPartitionsHandlers";
      public static EndpointId Id => new(Guid.Parse("D0A84C2E-7F15-4B93-8E6A-3C29B5F17E04"));

      readonly Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key _specification;
      internal TestEndpoint(Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key specification) => _specification = specification;

      protected override RetryPolicy RetryPolicy => _specification.RetryPolicy;

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.PartitionHandlingOrderBy(_specification.GetOrderingPartition);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((KeyedStep step, IUnitOfWorkResolver _) => _specification.HandleAsync(step))
         .ForTommand((UnorderedStep step, IUnitOfWorkResolver _) => _specification.HandleAsync(step), HandlingOrder.Unordered);
   }
}
