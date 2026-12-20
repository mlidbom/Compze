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
/// <see cref="KeyedStep"/>'s ordering partition by the step's key, and declines a step with no key, and every other tessage.<br/>
/// Steps reach it from units of work of its own, and from another exactly-once endpoint. The specification can hold a step's<br/>
/// handler until it lets it go, and fail the tries of a step's handling until it lets them succeed. The partitioner throws about<br/>
/// a step of one key.</summary>
public abstract class Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);

   ///<summary>The key the endpoint's ordering partitioner throws about.</summary>
   const string TheKeyThePartitionerThrowsAbout = "the partitioner throws";

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly ExactlyOnceEndpoint _otherEndpoint;
   readonly ConcurrentQueue<int> _handled = new();
   readonly ConcurrentDictionary<int, int> _tries = new();
   readonly ConcurrentDictionary<int, bool> _numbersWhoseHandlersAreHeld = new();
   readonly ConcurrentDictionary<int, bool> _numbersWhoseTriesFail = new();
   readonly ConcurrentQueue<IAtLeastOnceTessage> _tessagesThePartitionerWasAskedAbout = new();

   protected Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key()
   {
      _endpoint = _host.RegisterEndpoint(new TheEndpoint(this));
      _otherEndpoint = _host.RegisterEndpoint(new TheOtherEndpoint());
   }

   ///<summary>Passed through once by each step handled.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   ///<summary>Closed until the specification lets the held handlers go: a held step's handler waits in it.</summary>
   IThreadGate HeldHandlersGate { get; } = IThreadGate.NewClosed(HandlingTimeout, nameof(HeldHandlersGate));

   ///<summary>Passed through by each try that fails.</summary>
   IThreadGate FailedTriesGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(FailedTriesGate));

   ///<summary>The endpoint's retry policy: it gives up after 5 minutes unless a specification says otherwise.</summary>
   protected virtual RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.FromMinutes(5));

   ///<summary>The numbers of the steps handled, in the order their handlers ended.</summary>
   protected IReadOnlyList<int> HandledNumbers => [.. _handled];

   protected int TriesOf(int number) => _tries.GetValueOrDefault(number);

   protected IReadOnlyList<Type> TypesThePartitionerWasAskedAbout => [.. _tessagesThePartitionerWasAskedAbout.Select(it => it.GetType())];

   protected IReadOnlyList<int> NumbersOfTheStepsThePartitionerWasAskedAbout => [.. _tessagesThePartitionerWasAskedAbout.OfType<INumberedTessage>().Select(it => it.Number)];

   protected TestingEndpointHost Host => _host;

   protected IEndpoint Endpoint => _endpoint;

   protected void HoldTheHandlerOf(int number) => _numbersWhoseHandlersAreHeld[number] = true;

   protected void LetTheHeldHandlersGo() => HeldHandlersGate.Open();

   protected void FailTheTriesOf(int number) => _numbersWhoseTriesFail[number] = true;

   protected void LetTheTriesOfSucceed(int number) => _numbersWhoseTriesFail.TryRemove(number, out _);

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   ///<summary>Sends <paramref name="steps"/> to the endpoint itself, in order, in one unit of work, which then commits.</summary>
   protected async Task SendInOneUnitOfWorkAsync(params IExactlyOnceTommand[] steps) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var step in steps)
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(step, CancellationToken.None);
      });

   protected async Task SendFromTheOtherEndpointAsync(params IExactlyOnceTommand[] steps)
   {
      foreach(var step in steps)
         await _otherEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(step);
   }

   protected async Task AwaitHandledCountAsync(int count) => await HandledGate.AwaitPassedThroughCountEqualToAsync(count, timeout: HandlingTimeout);

   protected async Task AwaitAHeldHandlerWaitingAsync() => await HeldHandlersGate.AwaitQueueLengthEqualToAsync(1, timeout: HandlingTimeout);

   //Several tries can fail before the wait looks.
   protected async Task AwaitAFailedTryAsync() => await FailedTriesGate.AwaitAsync(it => it.Passed >= 1, timeout: HandlingTimeout);

   OrderingPartitionId? OrderingPartitionOf(IAtLeastOnceTessage tessage)
   {
      _tessagesThePartitionerWasAskedAbout.Enqueue(tessage);
      return tessage switch
      {
         KeyedStep { Key: TheKeyThePartitionerThrowsAbout } => throw new IntentionalFailureOfThePartitionerException(),
         KeyedStep { Key: {} key }                          => OrderingPartitionId.FromName(key),
         _                                                  => null
      };
   }

   async Task HandleAsync(INumberedTessage step)
   {
      _tries.AddOrUpdate(step.Number, 1, (_, tries) => tries + 1);
      if(_numbersWhoseHandlersAreHeld.ContainsKey(step.Number)) await HeldHandlersGate.AwaitPassThroughAsync();
      if(_numbersWhoseTriesFail.ContainsKey(step.Number))
      {
         await FailedTriesGate.AwaitPassThroughAsync();
         throw new IntentionalFailureOfATryException(step.Number);
      }

      _handled.Enqueue(step.Number);
      await HandledGate.AwaitPassThroughAsync();
   }

   public class when_a_steps_handler_is_held_and_a_step_of_its_key_and_one_of_another_key_are_sent_after_it
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      IReadOnlyList<int> _handledWhileTheFirstWasHeld = [];

      protected override async Task InitializeAsyncInternal()
      {
         HoldTheHandlerOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"));
         await AwaitAHeldHandlerWaitingAsync();
         await SendFromTheOtherEndpointAsync(new KeyedStep(2, "A"));
         await SendInOneUnitOfWorkAsync(new KeyedStep(3, "B"));
         await AwaitHandledCountAsync(1);
         _handledWhileTheFirstWasHeld = HandledNumbers;
         LetTheHeldHandlersGo();
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void the_step_of_the_other_key_is_handled_while_the_first_steps_handler_is_held() =>
         _handledWhileTheFirstWasHeld.Must().SequenceEqual([3]);

      [PCT] public void the_step_of_the_first_key_from_the_other_endpoint_is_handled_once_the_first_step_has_been() =>
         HandledNumbers.Must().SequenceEqual([3, 1, 2]);
   }

   public class when_a_steps_tries_fail_and_a_step_of_its_key_and_one_of_another_key_are_sent_after_its_first_try_has_failed
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      IReadOnlyList<int> _handledWhileTheFirstsTriesFailed = [];

      protected override async Task InitializeAsyncInternal()
      {
         FailTheTriesOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"));
         await AwaitAFailedTryAsync();
         await SendInOneUnitOfWorkAsync(new KeyedStep(2, "A"), new KeyedStep(3, "B"));
         await AwaitHandledCountAsync(1);
         _handledWhileTheFirstsTriesFailed = HandledNumbers;
         LetTheTriesOfSucceed(1);
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void the_step_of_the_other_key_is_handled_while_the_first_steps_tries_fail() =>
         _handledWhileTheFirstsTriesFailed.Must().SequenceEqual([3]);

      [PCT] public void the_second_step_of_the_first_key_is_handled_once_the_first_step_has_been() =>
         HandledNumbers.Must().SequenceEqual([3, 1, 2]);

      [PCT] public void the_first_step_is_tried_until_it_is_handled() => TriesOf(1).Must().BeGreaterThan(1);
   }

   public class when_a_steps_handler_is_held_and_a_step_with_no_key_and_then_one_of_another_key_are_sent_after_it
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      IReadOnlyList<int> _handledWhileTheFirstWasHeld = [];

      protected override async Task InitializeAsyncInternal()
      {
         HoldTheHandlerOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"));
         await AwaitAHeldHandlerWaitingAsync();
         await SendInOneUnitOfWorkAsync(new KeyedStep(2, key: null), new KeyedStep(3, "B"), new StepGivingUpItsPlace(4));
         await AwaitHandledCountAsync(1);
         _handledWhileTheFirstWasHeld = HandledNumbers;
         LetTheHeldHandlersGo();
         await AwaitHandledCountAsync(4);
      }

      [PCT] public void only_a_step_that_gives_up_its_place_is_handled_while_the_first_steps_handler_is_held() =>
         _handledWhileTheFirstWasHeld.Must().SequenceEqual([4]);

      [PCT] public void the_step_with_no_key_is_handled_after_the_first_and_the_step_of_the_other_key_after_it() =>
         HandledNumbers.Must().SequenceEqual([4, 1, 2, 3]);
   }

   public class when_a_steps_tries_keep_failing_and_the_endpoint_gives_up_on_it_at_once_and_a_step_of_its_key_is_sent_after_it
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      EndpointHandlingFailure _failure = null!;

      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);

      protected override async Task InitializeAsyncInternal()
      {
         FailTheTriesOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, "A"), new KeyedStep(2, "A"));
         _failure = await Host.AwaitHandlingFailureAsync<KeyedStep>();
         await AwaitHandledCountAsync(1);
      }

      [PCT] public void the_first_step_is_marked_failed() => _failure.Exception.Must().BeExactType<IntentionalFailureOfATryException>();

      [PCT] public void the_step_of_its_key_after_it_is_handled() => HandledNumbers.Must().SequenceEqual([2]);
   }

   public class when_the_other_endpoint_sends_a_step_the_partitioner_throws_about
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      AggregateException _fatalStop = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendFromTheOtherEndpointAsync(new KeyedStep(1, TheKeyThePartitionerThrowsAbout));
         _fatalStop = await Host.AwaitFatalStopAsync(Endpoint);
      }

      //The other endpoint holds what it sent the stopped endpoint, so the endpoints don't come to rest.
      protected override async Task DisposeAsyncInternal() => await Host.DisposeWithoutAwaitingTessagesInFlightAsync();

      [PCT] public void the_endpoint_stops_on_a_fatal_failure_caused_by_what_the_partitioner_threw() =>
         _fatalStop.InnerExceptions[0].InnerException.Must().BeExactType<IntentionalFailureOfThePartitionerException>();

      [PCT] public void the_steps_handler_never_runs() => TriesOf(1).Must().Be(0);
   }

   public class when_the_endpoint_sends_itself_a_step_the_partitioner_throws_about
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      Task _sending = null!;
      AggregateException _fatalStop = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _sending = SendInOneUnitOfWorkAsync(new KeyedStep(1, TheKeyThePartitionerThrowsAbout));
         await _sending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
         _fatalStop = await Host.AwaitFatalStopAsync(Endpoint);
      }

      //A stopped endpoint doesn't come to rest.
      protected override async Task DisposeAsyncInternal() => await Host.DisposeWithoutAwaitingTessagesInFlightAsync();

      [PCT] public void the_unit_of_work_that_sends_it_fails() => _sending.IsFaulted.Must().BeTrue();

      [PCT] public void the_endpoint_stops_on_a_fatal_failure_caused_by_what_the_partitioner_threw() =>
         _fatalStop.InnerExceptions[0].InnerException.Must().BeExactType<IntentionalFailureOfThePartitionerException>();

      [PCT] public void the_steps_handler_never_runs() => TriesOf(1).Must().Be(0);
   }

   public class when_the_other_endpoint_sends_a_step_whose_body_the_endpoint_cant_read_and_a_step_of_its_key_after_it
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      EndpointHandlingFailure _failure = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendFromTheOtherEndpointAsync(KeyedStep.WhichNoEndpointCanDeserialize(1, "A"), new KeyedStep(2, "A"));
         _failure = await Host.AwaitHandlingFailureAsync<KeyedStep>();
         await AwaitHandledCountAsync(1);
      }

      [PCT] public void the_partitioner_is_asked_only_about_the_step_after_it() => NumbersOfTheStepsThePartitionerWasAskedAbout.Must().SequenceEqual([2]);

      [PCT] public void the_step_is_marked_failed_with_the_failure_of_its_deserialization() =>
         _failure.Exception.Must().BeExactType<IntentionalDeserializationFailureException>();

      [PCT] public void its_handler_never_runs() => TriesOf(1).Must().Be(0);

      [PCT] public void the_step_of_its_key_after_it_is_handled() => HandledNumbers.Must().SequenceEqual([2]);
   }

   public class when_a_step_that_gives_up_its_place_and_a_keyed_step_are_sent
      : Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new StepGivingUpItsPlace(1), new KeyedStep(2, "A"));
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_partitioner_is_asked_only_about_the_keyed_step() =>
         TypesThePartitionerWasAskedAbout.Must().SequenceEqual([typeof(KeyedStep)]);
   }

   class IntentionalFailureOfATryException(int number) : Exception($"Intentional failure of a try of step {number}'s handling.");

   class IntentionalFailureOfThePartitionerException() : Exception("The endpoint's ordering partitioner intentionally failed to name a step's partition.");

   class TheOtherEndpoint : ExactlyOnceEndpointDeclaration<TheOtherEndpoint>, IEndpointIdentity
   {
      public static string Name => "OrderingPartitionsSender";
      public static EndpointId Id => new(Guid.Parse("6E2B9F31-0C47-4D8A-B5E3-91F7A2C0D468"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class TheEndpoint : ExactlyOnceEndpointDeclaration<TheEndpoint>, IEndpointIdentity
   {
      public static string Name => "OrderingPartitionsHandlers";
      public static EndpointId Id => new(Guid.Parse("D0A84C2E-7F15-4B93-8E6A-3C29B5F17E04"));

      readonly Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key _specification;
      internal TheEndpoint(Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key specification) => _specification = specification;

      protected override RetryPolicy RetryPolicy => _specification.RetryPolicy;

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.PartitionHandlingOrderBy(_specification.OrderingPartitionOf);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((KeyedStep step, IUnitOfWorkResolver _) => _specification.HandleAsync(step))
         .ForTommand((StepGivingUpItsPlace step, IUnitOfWorkResolver _) => _specification.HandleAsync(step), HandlingOrder.Unordered);
   }
}
