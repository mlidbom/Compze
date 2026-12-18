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

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint that partitions its handling order by key. It handles <see cref="KeyedStep"/>s with a<br/>
/// transactional handler, and runs <see cref="KeyedOutsideStep"/>s, at-least-once tommands, with a non-transactional handler that<br/>
/// runs one try at a time, and tries a tommand again a minute after a try of it fails. Its ordering partitioner names a step's or a<br/>
/// tommand's partition by its key, and declines one with no key. Its retry policy gives up after 5 minutes. Its clock is a<br/>
/// <see cref="FakeTimeProvider"/>, which the specification moves. Its work when claimed takes offline the partitions the<br/>
/// specification holds offline.</summary>
///<remarks>The specification can hold a handler until it lets it go or its try is cancelled, fail a number of tries of a step or<br/>
/// tommand, take partitions offline and bring them back, and stop the endpoint and start it again over the same databases.</remarks>
public abstract class PartitionedHandlingOrderFixture : UniversalTestBase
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
   readonly ConcurrentDictionary<int, int> _howManyTriesFailOfEachNumber = new();
   readonly ConcurrentQueue<IAtLeastOnceTessage> _tessagesThePartitionerWasAskedAbout = new();
   readonly ConcurrentDictionary<string, bool> _keysOfThePartitionsHeldOffline = new();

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

   protected void FailTheTriesOf(int number) => FailTheFirstTriesOf(number, int.MaxValue);

   protected void FailTheFirstTriesOf(int number, int howMany) => _howManyTriesFailOfEachNumber[number] = howMany;

   protected void LetTheTriesOfSucceed(int number) => _howManyTriesFailOfEachNumber.TryRemove(number, out _);

   ///<summary>Takes the partition of <paramref name="key"/> offline, and holds it offline across the endpoint's restarts.</summary>
   protected void TakeOffline(string key)
   {
      _keysOfThePartitionsHeldOffline[key] = true;
      _endpoint.ServiceLocator.Resolve<IOrderingPartitions>().TakeOffline(OrderingPartitionId.Named(key));
   }

   protected void BringOnline(string key)
   {
      _keysOfThePartitionsHeldOffline.TryRemove(key, out _);
      _endpoint.ServiceLocator.Resolve<IOrderingPartitions>().BringOnline(OrderingPartitionId.Named(key));
   }

   ///<summary>Moves the endpoint's clock on by <paramref name="time"/>.</summary>
   protected void MoveTheClockOn(TimeSpan time) => _clock.Advance(time);

   ///<summary>Moves the endpoint's clock to when a tommand whose try failed now is tried again.</summary>
   protected void MoveTheClockToWhenAFailedTommandIsTriedAgain() => MoveTheClockOn(TheWaitBeforeATommandIsTriedAgain);

   protected override async Task InitializeAsyncInternal() => await StartTheEndpointAsync();

   protected override async Task DisposeAsyncInternal()
   {
      LetTheHeldHandlersGo();
      if(_host != null) await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   ///<summary>Stops the endpoint, as an application stops it, and disposes its host: <see cref="StartTheEndpointAgainAsync"/> starts<br/>
   /// it again.</summary>
   protected async Task StopTheEndpointAsync()
   {
      await _endpoint.StopAsync();
      var host = TakeTheHost();
      //What the endpoint left unhandled is in flight still.
      await host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();
   }

   ///<summary>Disposes the endpoint's host, which first waits for its endpoints to be at rest, with no tessage in flight:<br/>
   /// <see cref="StartTheEndpointAgainAsync"/> starts it again.</summary>
   protected async Task DisposeTheHostAsync() => await TakeTheHost().DisposeAsync();

   ///<summary>Starts the stopped endpoint again in a new host, over the same databases.</summary>
   protected async Task StartTheEndpointAgainAsync() => await StartTheEndpointAsync();

   ///<summary>Sends <paramref name="tommands"/> to the endpoint itself, in order, in one unit of work, which then commits.</summary>
   protected async Task SendInOneUnitOfWorkAsync(params IAtLeastOnceTommand[] tommands) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var tommand in tommands)
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand, CancellationToken.None);
      });

   protected async Task AwaitHandledCountAsync(int count) => await HandledGate.AwaitPassedThroughCountEqualToAsync(count, timeout: HandlingTimeout);

   protected async Task AwaitAHeldHandlerWaitingAsync() => await HeldHandlersGate.AwaitQueueLengthEqualToAsync(1, timeout: HandlingTimeout);

   protected async Task AwaitAFailedTryAsync() => await AwaitFailedTriesAsync(1);

   protected async Task AwaitFailedTriesAsync(int count) => await FailedTriesGate.AwaitAsync(it => it.Passed >= count, timeout: HandlingTimeout);

   ///<summary>Awaits a failed try that the endpoint has recorded: from then on, the tommand is not tried again before its time,<br/>
   /// whether its process goes on or stops.</summary>
   protected async Task AwaitARecordedFailedTryAsync() => await RecordedFailedTriesGate.AwaitAsync(it => it.Passed >= 1, timeout: HandlingTimeout);

   async Task StartTheEndpointAsync()
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      _endpoint = _host.RegisterEndpoint(new TheEndpoint(this));
      await _host.StartAsync();
   }

   TestingEndpointHost TakeTheHost()
   {
      var host = _host!;
      _host = null;
      return host;
   }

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
      var thisTry = _tries.AddOrUpdate(tessage.Number, 1, (_, tries) => tries + 1);
      if(_numbersWhoseHandlersAreHeld.ContainsKey(tessage.Number)) await HeldHandlersGate.AwaitPassThroughAsync(cancellationToken);
      if(thisTry <= _howManyTriesFailOfEachNumber.GetValueOrDefault(tessage.Number))
      {
         await FailedTriesGate.AwaitPassThroughAsync(CancellationToken.None);
         throw new IntentionalFailureOfATryException(tessage.Number);
      }

      _handled.Enqueue(tessage.Number);
      await HandledGate.AwaitPassThroughAsync(CancellationToken.None);
   }

   async Task TakeOfflineThePartitionsHeldOfflineAsync(IRootResolver resolver, CancellationToken _)
   {
      foreach(var key in _keysOfThePartitionsHeldOffline.Keys) resolver.Resolve<IOrderingPartitions>().TakeOffline(OrderingPartitionId.Named(key));
      await Task.CompletedTask;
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

      readonly PartitionedHandlingOrderFixture _specification;
      internal TheEndpoint(PartitionedHandlingOrderFixture specification) => _specification = specification;

      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.FromMinutes(5));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.PartitionTheHandlingOrderBy(_specification.OrderingPartitionOf)
                 .WhenClaimed(_specification.TakeOfflineThePartitionsHeldOfflineAsync)
                 .Registrar.Register(Singleton.For<TimeProvider>().Instance(_specification._clock));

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
