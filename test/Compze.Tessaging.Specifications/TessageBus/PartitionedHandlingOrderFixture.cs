using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint partitions handling by key. <see cref="KeyedStep"/> has a transactional handler.<br/>
/// <see cref="KeyedOutsideStep"/> has a nontransactional handler that runs one handling attempt at a time<br/>
/// and retries after one minute. The partitioner returns null for tessages without a key.<br/>
/// The specification advances a <see cref="FakeTimeProvider"/> and controls handler failures, blocked handlers<br/>
/// and offline partitions. The retry policy gives up after five minutes. Restarting uses the same databases<br/>
/// and restores offline partitions when the endpoint is claimed.</summary>
public abstract class PartitionedHandlingOrderFixture : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);
   static readonly TimeSpan TommandRetryDelay = TimeSpan.FromMinutes(1);

   readonly FakeTimeProvider _clock = new(new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero));

   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                  ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                                                                  .Build();

   TestingEndpointHost? _host;
   protected TestingEndpointHost Host => _host!;
   ExactlyOnceEndpoint _endpoint = null!;
   readonly ConcurrentQueue<int> _handled = new();
   readonly ConcurrentDictionary<int, int> _handlingAttempts = new();
   readonly ConcurrentQueue<(int Number, int? PreviousAttemptWithoutOutcome)> _tommandHandlingAttempts = new();
   readonly ConcurrentDictionary<int, bool> _blockedHandlerNumbers = new();
   readonly ConcurrentDictionary<int, int> _failureCountsByNumber = new();
   readonly ConcurrentQueue<IAtLeastOnceTessage> _partitionerInputs = new();
   readonly ConcurrentDictionary<string, bool> _offlinePartitionKeys = new();

   ///<summary>Passed through once by each step or tommand handled.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   ///<summary>Closed until the specification releases the blocked handlers: a held handler waits in it, until its handling attempt is cancelled.</summary>
   IThreadGate BlockedHandlersGate { get; } = IThreadGate.NewClosed(HandlingTimeout, nameof(BlockedHandlersGate));

   ///<summary>Passed through by each handling attempt that fails.</summary>
   IThreadGate FailedHandlingAttemptsGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(FailedHandlingAttemptsGate));

   ///<summary>Passed through as the endpoint reports each failed handling attempt it recorded (<see cref="ITessageHandlingAttemptFailed"/>).</summary>
   IThreadGate RecordedFailedHandlingAttemptsGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(RecordedFailedHandlingAttemptsGate));

   ///<summary>The numbers of the steps and tommands handled, in the order their handlers ended.</summary>
   protected IReadOnlyList<int> HandledNumbers => [.. _handled];

   protected int GetHandlingAttemptCount(int number) => _handlingAttempts.GetValueOrDefault(number);

   ///<summary>For each handling attempt of tommand <paramref name="number"/>, the previous attempt number reported<br/>
   /// without an outcome, or null if none was reported.</summary>
   protected IReadOnlyList<int?> GetPreviousAttemptsWithoutOutcome(int number) => [.. _tommandHandlingAttempts.Where(it => it.Number == number).Select(it => it.PreviousAttemptWithoutOutcome)];

   protected IReadOnlyList<Type> PartitionerInputTypes => [.. _partitionerInputs.Select(it => it.GetType())];

   protected void BlockHandler(int number) => _blockedHandlerNumbers[number] = true;

   protected void UnblockHandler(int number) => _blockedHandlerNumbers.TryRemove(number, out _);

   protected void ReleaseBlockedHandlers() => BlockedHandlersGate.Open();

   protected void FailHandlingAttempts(int number) => FailInitialHandlingAttempts(number, int.MaxValue);

   protected void FailInitialHandlingAttempts(int number, int failureCount) => _failureCountsByNumber[number] = failureCount;

   protected void AllowSuccessfulHandling(int number) => _failureCountsByNumber.TryRemove(number, out _);

   ///<summary>Takes the partition of <paramref name="key"/> offline, and holds it offline across the endpoint's restarts.</summary>
   protected void TakeOffline(string key)
   {
      _offlinePartitionKeys[key] = true;
      _endpoint.ServiceLocator.Resolve<IOrderingPartitions>().TakeOffline(OrderingPartitionId.FromName(key));
   }

   protected void BringOnline(string key)
   {
      _offlinePartitionKeys.TryRemove(key, out _);
      _endpoint.ServiceLocator.Resolve<IOrderingPartitions>().BringOnline(OrderingPartitionId.FromName(key));
   }

   ///<summary>Moves the endpoint's clock on by <paramref name="time"/>.</summary>
   protected void AdvanceClock(TimeSpan time) => _clock.Advance(time);

   ///<summary>Moves the endpoint's clock to when a tommand whose handling attempt failed now is retried.</summary>
   protected void AdvanceClockToTommandRetry() => AdvanceClock(TommandRetryDelay);

   protected override async Task InitializeAsyncInternal() => await StartEndpointAsync();

   protected override async Task DisposeAsyncInternal()
   {
      ReleaseBlockedHandlers();
      if(_host != null) await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   ///<summary>Stops the endpoint, as an application stops it, and disposes its host: <see cref="RestartEndpointAsync"/> starts<br/>
   /// it again.</summary>
   protected async Task StopEndpointAsync()
   {
      await _endpoint.StopAsync();
      var host = DetachHost();
      //What the endpoint left unhandled is in flight still.
      await host.DisposeWithoutAwaitingTessagesInFlightAsync();
   }

   ///<summary>Starts the stopped endpoint again in a new host, over the same databases.</summary>
   protected async Task RestartEndpointAsync() => await StartEndpointAsync();

   ///<summary>Sends <paramref name="tommands"/> to the endpoint itself, in order, in one unit of work, which then commits.</summary>
   protected async Task SendInUnitOfWorkAsync(params IAtLeastOnceTommand[] tommands) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var tommand in tommands)
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand, CancellationToken.None);
      });

   protected async Task AwaitHandledCountAsync(int count) => await HandledGate.AwaitPassedThroughCountEqualToAsync(count, timeout: HandlingTimeout);

   protected async Task AwaitBlockedHandlerAsync() => await BlockedHandlersGate.AwaitQueueLengthEqualToAsync(1, timeout: HandlingTimeout);

   protected async Task AwaitFailedHandlingAttemptAsync() => await AwaitFailedHandlingAttemptsAsync(1);

   protected async Task AwaitFailedHandlingAttemptsAsync(int count) => await FailedHandlingAttemptsGate.AwaitAsync(it => it.Passed >= count, timeout: HandlingTimeout);

   ///<summary>Awaits a failed handling attempt that the endpoint has recorded: from then on, the tommand is not retried before its time,<br/>
   /// whether its process goes on or stops.</summary>
   protected async Task AwaitRecordedFailedHandlingAttemptAsync() => await RecordedFailedHandlingAttemptsGate.AwaitAsync(it => it.Passed >= 1, timeout: HandlingTimeout);

   async Task StartEndpointAsync()
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      _endpoint = _host.RegisterEndpoint(new TestEndpoint(this));
      await _host.StartAsync();
   }

   TestingEndpointHost DetachHost()
   {
      var host = Host;
      _host = null;
      return host;
   }

   OrderingPartitionId? GetOrderingPartition(IAtLeastOnceTessage tessage)
   {
      _partitionerInputs.Enqueue(tessage);
      return tessage switch
      {
         KeyedOutsideStep { Key: {} key } => OrderingPartitionId.FromName(key),
         KeyedStep { Key: {} key }        => OrderingPartitionId.FromName(key),
         _                                => null
      };
   }

   async Task<TommandHandlerResult> RunAsync(KeyedOutsideStep tommand, ITommandHandlingAttempt attempt)
   {
      _tommandHandlingAttempts.Enqueue((tommand.Number, attempt.PreviousAttemptWithoutOutcome?.Number));
      await HandleAsync(tommand, attempt.CancellationToken);
      return new TommandHandlerResult();
   }

   async Task HandleAsync(INumberedTessage tessage, CancellationToken cancellationToken)
   {
      var handlingAttempt = _handlingAttempts.AddOrUpdate(tessage.Number, 1, (_, attempts) => attempts + 1);
      if(_blockedHandlerNumbers.ContainsKey(tessage.Number)) await BlockedHandlersGate.AwaitPassThroughAsync(cancellationToken);
      if(handlingAttempt <= _failureCountsByNumber.GetValueOrDefault(tessage.Number))
      {
         await FailedHandlingAttemptsGate.AwaitPassThroughAsync(CancellationToken.None);
         throw new IntentionalHandlingAttemptFailureException(tessage.Number);
      }

      _handled.Enqueue(tessage.Number);
      await HandledGate.AwaitPassThroughAsync(CancellationToken.None);
   }

   async Task RestoreOfflinePartitionsAsync(IRootResolver resolver, CancellationToken _)
   {
      foreach(var key in _offlinePartitionKeys.Keys) resolver.Resolve<IOrderingPartitions>().TakeOffline(OrderingPartitionId.FromName(key));
      await Task.CompletedTask;
   }

   class IntentionalHandlingAttemptFailureException(int number) : Exception($"Intentional failure of a handling attempt for tessage {number}.");

   sealed class OneMinuteRetryPolicy : IRetryPolicy<KeyedOutsideStep>
   {
      public ITommandRetryDecision Decide(KeyedOutsideStep tommand, IFailedTommandHandlingAttempt failedAttempt) => ITommandRetryDecision.RetryAfter(TommandRetryDelay);
   }

   class TestEndpoint : ExactlyOnceEndpointDeclaration<TestEndpoint>, IEndpointIdentity
   {
      public static string Name => "PartitionedOutsideSteps";
      public static EndpointId Id => new(Guid.Parse("0C5E2A71-93B4-4F6D-A8E2-5D17C3B9F046"));

      readonly PartitionedHandlingOrderFixture _specification;
      internal TestEndpoint(PartitionedHandlingOrderFixture specification) => _specification = specification;

      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.FromMinutes(5));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.PartitionHandlingOrderBy(_specification.GetOrderingPartition)
                 .OnClaimed(_specification.RestoreOfflinePartitionsAsync)
                 .Registrar.Register(Singleton.For<TimeProvider>().Instance(_specification._clock));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<KeyedOutsideStep, ITommandHandlingAttempt>(_specification.RunAsync, new TommandExecutionPolicy<KeyedOutsideStep>
         {
            HandlingAttemptTimeout = TimeSpan.FromMinutes(2), MaximumConcurrentHandlingAttempts = 1, RetryPolicy = new OneMinuteRetryPolicy()
         });

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((KeyedStep step, IUnitOfWorkResolver _, CancellationToken cancellationToken) => _specification.HandleAsync(step, cancellationToken));

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar registrar) =>
         registrar.ForTevent((ITessageHandlingAttemptFailed _, IScopeResolver _) => _specification.RecordedFailedHandlingAttemptsGate.AwaitPassThroughAsync(CancellationToken.None));
   }
}
