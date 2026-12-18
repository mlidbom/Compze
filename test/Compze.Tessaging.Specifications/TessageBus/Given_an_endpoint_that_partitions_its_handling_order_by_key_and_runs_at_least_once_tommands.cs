using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint that partitions its handling order by key, and runs at-least-once tommands,<br/>
/// <see cref="KeyedOutsideStep"/>s, with a non-transactional handler that runs one try at a time, and tries a tommand again a<br/>
/// minute after a try of it fails. It handles <see cref="KeyedStep"/>s with a transactional handler. Its ordering partitioner names a<br/>
/// tommand's or a step's partition by its key, and declines one with no key. Its clock is a <see cref="FakeTimeProvider"/>, which the<br/>
/// specification moves. The specification can hold a handler until it lets it go or its try is cancelled, fail the tries of a<br/>
/// tommand, and stop the endpoint and start it again over the same databases.</summary>
public abstract class Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);
   static readonly TimeSpan TheWaitBeforeATommandIsTriedAgain = TimeSpan.FromMinutes(1);

   readonly FakeTimeProvider _clock = new(new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero));

   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                  ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                                                                  .Build();

   TestingEndpointHost? _host;
   ExactlyOnceEndpoint _endpoint = null!;
   readonly ConcurrentQueue<int> _handled = new();
   readonly ConcurrentDictionary<int, int> _tries = new();
   readonly ConcurrentQueue<(int Number, int? PreviousTryWithoutOutcome)> _triesOfTommands = new();
   readonly ConcurrentDictionary<int, bool> _numbersWhoseHandlersAreHeld = new();
   readonly ConcurrentDictionary<int, bool> _numbersWhoseTriesFail = new();
   readonly ConcurrentQueue<IAtLeastOnceTessage> _tessagesThePartitionerWasAskedAbout = new();

   ///<summary>Passed through once by each step or tommand handled.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   ///<summary>Closed until the specification lets the held handlers go: a held handler waits in it, until its try is cancelled.</summary>
   IThreadGate HeldHandlersGate { get; } = IThreadGate.NewClosed(HandlingTimeout, nameof(HeldHandlersGate));

   ///<summary>Passed through by each try that fails.</summary>
   IThreadGate FailedTriesGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(FailedTriesGate));

   ///<summary>Passed through as the endpoint tells of each failed try it recorded (<see cref="ITessageTryFailed"/>).</summary>
   IThreadGate RecordedFailedTriesGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(RecordedFailedTriesGate));

   ///<summary>The numbers of the steps and tommands handled, in the order their handlers ended.</summary>
   protected IReadOnlyList<int> HandledNumbers => [.. _handled];

   protected int TriesOf(int number) => _tries.GetValueOrDefault(number);

   ///<summary>The try of the tommand numbered <paramref name="number"/> that each of its tries was told had no outcome, in the order<br/>
   /// they ran.</summary>
   protected IReadOnlyList<int?> PreviousTriesWithoutOutcomeOf(int number) => [.. _triesOfTommands.Where(it => it.Number == number).Select(it => it.PreviousTryWithoutOutcome)];

   protected IReadOnlyList<Type> TypesThePartitionerWasAskedAbout => [.. _tessagesThePartitionerWasAskedAbout.Select(it => it.GetType())];

   protected void HoldTheHandlerOf(int number) => _numbersWhoseHandlersAreHeld[number] = true;

   protected void StopHoldingTheHandlerOf(int number) => _numbersWhoseHandlersAreHeld.TryRemove(number, out _);

   protected void LetTheHeldHandlersGo() => HeldHandlersGate.Open();

   protected void FailTheTriesOf(int number) => _numbersWhoseTriesFail[number] = true;

   protected void LetTheTriesOfSucceed(int number) => _numbersWhoseTriesFail.TryRemove(number, out _);

   ///<summary>Moves the endpoint's clock to when a tommand whose try failed now is tried again.</summary>
   protected void MoveTheClockToWhenAFailedTommandIsTriedAgain() => _clock.Advance(TheWaitBeforeATommandIsTriedAgain);

   protected override async Task InitializeAsyncInternal() => await StartHostAsync();

   protected override async Task DisposeAsyncInternal()
   {
      LetTheHeldHandlersGo();
      if(_host != null) await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   async Task StartHostAsync()
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      _endpoint = _host.RegisterEndpoint(new TheEndpoint(this));
      await _host.StartAsync();
   }

   ///<summary>Stops the endpoint, as an application stops it, and disposes its host: <see cref="StartTheEndpointAgainAsync"/> starts<br/>
   /// it again.</summary>
   protected async Task StopTheEndpointAsync()
   {
      await _endpoint.StopAsync();
      var host = _host!;
      _host = null;
      //What the endpoint left unhandled is in flight still.
      await host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();
   }

   ///<summary>Starts the stopped endpoint again in a new host, over the same databases.</summary>
   protected async Task StartTheEndpointAgainAsync() => await StartHostAsync();

   ///<summary>Sends <paramref name="tommands"/> to the endpoint itself, in order, in one unit of work, which then commits.</summary>
   protected async Task SendInOneUnitOfWorkAsync(params IAtLeastOnceTommand[] tommands) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var tommand in tommands)
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand, CancellationToken.None);
      });

   protected async Task AwaitHandledCountAsync(int count) => await HandledGate.AwaitPassedThroughCountEqualToAsync(count, timeout: HandlingTimeout);

   protected async Task AwaitAHeldHandlerWaitingAsync() => await HeldHandlersGate.AwaitQueueLengthEqualToAsync(1, timeout: HandlingTimeout);

   protected async Task AwaitAFailedTryAsync() => await FailedTriesGate.AwaitAsync(it => it.Passed >= 1, timeout: HandlingTimeout);

   ///<summary>Awaits a failed try that the endpoint has recorded: from then on, the tommand is not tried again before its time,<br/>
   /// whether its process goes on or stops.</summary>
   protected async Task AwaitARecordedFailedTryAsync() => await RecordedFailedTriesGate.AwaitAsync(it => it.Passed >= 1, timeout: HandlingTimeout);

   OrderingPartitionId? OrderingPartitionOf(IAtLeastOnceTessage tessage)
   {
      _tessagesThePartitionerWasAskedAbout.Enqueue(tessage);
      return tessage switch
      {
         KeyedOutsideStep { Key: {} key } => OrderingPartitionId.Named(key),
         KeyedStep { Key: {} key }        => OrderingPartitionId.Named(key),
         _                                => null
      };
   }

   async Task<TommandHandlerResult> RunAsync(KeyedOutsideStep tommand, ITommandAttempt attempt)
   {
      _triesOfTommands.Enqueue((tommand.Number, attempt.PreviousAttemptWithoutOutcome?.Number));
      await HandleAsync(tommand, attempt.CancellationToken);
      return new TommandHandlerResult();
   }

   async Task HandleAsync(INumberedTessage tessage, CancellationToken cancellationToken)
   {
      _tries.AddOrUpdate(tessage.Number, 1, (_, tries) => tries + 1);
      if(_numbersWhoseHandlersAreHeld.ContainsKey(tessage.Number)) await HeldHandlersGate.AwaitPassThroughAsync(cancellationToken);
      if(_numbersWhoseTriesFail.ContainsKey(tessage.Number))
      {
         await FailedTriesGate.AwaitPassThroughAsync(CancellationToken.None);
         throw new IntentionalFailureOfATryException(tessage.Number);
      }

      _handled.Enqueue(tessage.Number);
      await HandledGate.AwaitPassThroughAsync(CancellationToken.None);
   }

   public class when_a_tommands_first_try_fails_and_a_tommand_of_its_key_and_one_of_another_key_are_sent_after_it
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledWhileTheFirstWaitedToBeTriedAgain = [];

      protected override async Task InitializeAsyncInternal()
      {
         FailTheTriesOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, "A"));
         await AwaitAFailedTryAsync();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(2, "A"), new KeyedOutsideStep(3, "B"));
         //Handled once the first waits to be tried again: the handler runs one try at a time.
         await AwaitHandledCountAsync(1);
         _handledWhileTheFirstWaitedToBeTriedAgain = HandledNumbers;
         LetTheTriesOfSucceed(1);
         MoveTheClockToWhenAFailedTommandIsTriedAgain();
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void the_tommand_of_the_other_key_is_handled_while_the_first_waits_to_be_tried_again() =>
         _handledWhileTheFirstWaitedToBeTriedAgain.Must().SequenceEqual([3]);

      [PCT] public void the_tommand_of_the_first_key_is_handled_once_the_first_has_been() => HandledNumbers.Must().SequenceEqual([3, 1, 2]);

      [PCT] public void the_first_tommand_is_tried_twice() => TriesOf(1).Must().Be(2);
   }

   public class when_a_step_with_no_key_is_held_and_a_tommand_with_no_key_is_sent_after_it
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledWhileTheStepWasHeld = [];

      protected override async Task InitializeAsyncInternal()
      {
         HoldTheHandlerOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedStep(1, key: null), new KeyedOutsideStep(2, key: null));
         await AwaitAHeldHandlerWaitingAsync();
         await AwaitHandledCountAsync(1);
         _handledWhileTheStepWasHeld = HandledNumbers;
         LetTheHeldHandlersGo();
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_partitioner_is_asked_about_the_step_and_the_tommand() =>
         TypesThePartitionerWasAskedAbout.Must().SequenceEqual([typeof(KeyedStep), typeof(KeyedOutsideStep)]);

      [PCT] public void the_tommand_is_handled_while_the_steps_handler_is_held() => _handledWhileTheStepWasHeld.Must().SequenceEqual([2]);
   }

   public class when_a_tommands_try_runs_with_a_step_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledByTheStoppedEndpoint = [];

      protected override async Task InitializeAsyncInternal()
      {
         HoldTheHandlerOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, "A"), new KeyedStep(2, "A"));
         await AwaitAHeldHandlerWaitingAsync();
         StopHoldingTheHandlerOf(1);
         //The stop cancels the tommand's try as it begins, and handles what it can before it ends.
         await StopTheEndpointAsync();
         _handledByTheStoppedEndpoint = HandledNumbers;
         await StartTheEndpointAgainAsync();
         await AwaitHandledCountAsync(2);
      }

      [PCT] public void the_step_is_not_handled_as_the_endpoint_stops() => _handledByTheStoppedEndpoint.Must().BeEmpty();

      [PCT] public void the_tommand_is_tried_again_after_the_start_told_of_its_try_without_outcome() =>
         PreviousTriesWithoutOutcomeOf(1).Must().SequenceEqual([null, 1]);

      [PCT] public void the_step_is_handled_after_the_tommand() => HandledNumbers.Must().SequenceEqual([1, 2]);
   }

   public class when_a_tommands_first_try_fails_with_a_tommand_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again
      : Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands
   {
      IReadOnlyList<int> _handledWhileTheFirstWaitedToBeTriedAgain = [];

      protected override async Task InitializeAsyncInternal()
      {
         FailTheTriesOf(1);
         await base.InitializeAsyncInternal();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(1, "A"), new KeyedOutsideStep(2, "A"));
         await AwaitARecordedFailedTryAsync();
         await StopTheEndpointAsync();
         await StartTheEndpointAgainAsync();
         await SendInOneUnitOfWorkAsync(new KeyedOutsideStep(3, "B"));
         //Handled once the first waits to be tried again: the handler runs one try at a time.
         await AwaitHandledCountAsync(1);
         _handledWhileTheFirstWaitedToBeTriedAgain = HandledNumbers;
         LetTheTriesOfSucceed(1);
         MoveTheClockToWhenAFailedTommandIsTriedAgain();
         await AwaitHandledCountAsync(3);
      }

      [PCT] public void after_the_start_only_the_tommand_of_the_other_key_is_handled_while_the_first_waits_to_be_tried_again() =>
         _handledWhileTheFirstWaitedToBeTriedAgain.Must().SequenceEqual([3]);

      [PCT] public void the_tommand_of_the_first_key_is_handled_once_the_first_has_been() => HandledNumbers.Must().SequenceEqual([3, 1, 2]);

      [PCT] public void the_first_tommand_is_tried_twice() => TriesOf(1).Must().Be(2);
   }

   class IntentionalFailureOfATryException(int number) : Exception($"Intentional failure of a try of {number}'s handling.");

   sealed class TryAgainAfterAMinute : IRetryPolicy<KeyedOutsideStep>
   {
      public ITommandRetryDecision AfterFailure(KeyedOutsideStep tommand, IFailedTommandAttempt failedTry) => ITommandRetryDecision.RetryAfter(TheWaitBeforeATommandIsTriedAgain);
   }

   class TheEndpoint : ExactlyOnceEndpointDeclaration<TheEndpoint>, IEndpointIdentity
   {
      public static string Name => "PartitionedOutsideSteps";
      public static EndpointId Id => new(Guid.Parse("0C5E2A71-93B4-4F6D-A8E2-5D17C3B9F046"));

      readonly Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands _specification;
      internal TheEndpoint(Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands specification) => _specification = specification;

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
      {
         endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_specification._clock));
         endpoint.PartitionTheHandlingOrderBy(_specification.OrderingPartitionOf);
      }

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<KeyedOutsideStep, ITommandAttempt>(_specification.RunAsync, new TommandExecutionPolicy<KeyedOutsideStep>
         {
            CancelTryAfter = TimeSpan.FromMinutes(2), MaximumConcurrentTries = 1, RetryPolicy = new TryAgainAfterAMinute()
         });

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((KeyedStep step, IUnitOfWorkResolver _, CancellationToken cancellationToken) => _specification.HandleAsync(step, cancellationToken));

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar registrar) =>
         registrar.ForTevent((ITessageTryFailed _, IScopeResolver _) => _specification.RecordedFailedTriesGate.AwaitPassThroughAsync(CancellationToken.None));
   }
}
