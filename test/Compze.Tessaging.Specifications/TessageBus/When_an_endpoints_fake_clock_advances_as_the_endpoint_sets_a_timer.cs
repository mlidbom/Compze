using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>The clock of an endpoint is a <see cref="TimerRacingFakeTimeProvider"/>, which advances after the endpoint has read it and before the<br/>
/// timer that the endpoint sets counts. What the endpoint waits for still comes when the clock reaches its time: a clock advanced by<br/>
/// hand doesn't go on by itself, so what came late would never come.</summary>
public class When_an_endpoints_fake_clock_advances_as_the_endpoint_sets_a_timer : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);
   static readonly DateTimeOffset Start = new(2031, 1, 1, 0, 0, 0, TimeSpan.Zero);
   static readonly TimeSpan OneTick = TimeSpan.FromTicks(1);

   ///<summary>The endpoint's delay before the fourth handling attempt. It makes the second and the third at once.</summary>
   static readonly TimeSpan FirstTransactionalRetryDelay = TimeSpan.FromSeconds(1);

   static readonly TimeSpan SchedulingDelay = TimeSpan.FromSeconds(30);
   static readonly TimeSpan NonTransactionalRetryDelay = TimeSpan.FromSeconds(40);
   static readonly TimeSpan HandlingAttemptTimeout = TimeSpan.FromSeconds(50);

   readonly TimerRacingFakeTimeProvider _clock = new(Start);
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.RegisterSingleConnectionMatrixDbPool()).Build();
   readonly IThreadGate _teventHandled = IThreadGate.NewOpen(HandlingTimeout);
   readonly IThreadGate _tommandHandled = IThreadGate.NewOpen(HandlingTimeout);
   readonly IThreadGate _handlingAttemptStarted = IThreadGate.NewOpen(HandlingTimeout);
   readonly IThreadGate _handlingAttemptCancelled = IThreadGate.NewOpen(HandlingTimeout);
   bool _waitForCancellation;
   int _failuresLeft;
   TestingEndpointHost _host = null!;
   ExactlyOnceEndpoint _endpoint = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _host = MatrixEndpointHost.Create(_root);
      _endpoint = _host.RegisterEndpoint(new Worker(this));
      await _host.StartAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _clock.Advance(TimeSpan.FromDays(1)); //Disposing the host would wait for what a failed fact left waiting for the clock.
      try { await _host.DisposeAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   [PCT] public async Task a_scheduled_tevent_whose_time_the_clock_reaches_is_published()
   {
      var advanced = _clock.AdvanceBeforeTimerCounts(SchedulingDelay, SchedulingDelay);
      await ScheduleTeventAsync();
      await AwaitAsync(advanced);
      await AwaitPassedAsync(_teventHandled);
   }

   [PCT] public async Task a_scheduled_tevent_whose_time_the_clock_passes_is_published()
   {
      var advanced = _clock.AdvanceBeforeTimerCounts(SchedulingDelay, TimeSpan.FromDays(1));
      await ScheduleTeventAsync();
      await AwaitAsync(advanced);
      await AwaitPassedAsync(_teventHandled);
   }

   [PCT] public async Task a_scheduled_tevent_that_the_clock_comes_closer_to_is_published_at_the_very_tick_it_is_due()
   {
      var advanced = _clock.AdvanceBeforeTimerCounts(SchedulingDelay, TimeSpan.FromSeconds(15));
      await ScheduleTeventAsync();
      await AwaitAsync(advanced);
      await AssertPublishedAtItsVeryTickAsync();
   }

   [PCT] public async Task a_scheduled_tevent_that_the_clock_comes_a_tick_closer_to_is_published_at_the_very_tick_it_is_due()
   {
      var advanced = _clock.AdvanceBeforeTimerCounts(SchedulingDelay, OneTick);
      await ScheduleTeventAsync();
      await AwaitAsync(advanced);
      await AssertPublishedAtItsVeryTickAsync();
   }

   [PCT] public async Task a_scheduled_tevent_that_the_clock_comes_closer_to_each_time_the_timer_is_set_is_published_when_the_clock_reaches_its_time()
   {
      var advanced = _clock.AdvanceBeforeTimerCounts(SchedulingDelay, [.. Enumerable.Repeat(TimeSpan.FromSeconds(5), 5)]);
      await ScheduleTeventAsync();
      await AwaitAsync(advanced);
      _clock.SetUtcNow(Start + SchedulingDelay);
      await AwaitPassedAsync(_teventHandled);
   }

   [PCT] public async Task a_scheduled_tevent_whose_time_the_clock_reaches_once_the_timer_counts_is_published_once()
   {
      var advanced = _clock.AdvanceOnceTimerCounts(SchedulingDelay, SchedulingDelay);
      await ScheduleTeventAsync();
      await AwaitAsync(advanced);
      await AwaitPassedAsync(_teventHandled);
      await _host.AwaitNoTessagesInFlightAsync();
      _teventHandled.Passed.Must().Be(1);
   }

   [PCT] public async Task a_handling_attempt_whose_timeout_the_clock_reaches_is_cancelled()
   {
      _waitForCancellation = true;
      var advanced = _clock.AdvanceBeforeTimerCounts(HandlingAttemptTimeout, HandlingAttemptTimeout);
      await SendAsync(new KeyedOutsideStep(1, key: null));
      await AwaitAsync(advanced);
      await AwaitPassedAsync(_handlingAttemptCancelled);
      await _host.AwaitHandlingFailureAsync<KeyedOutsideStep>();
   }

   [PCT] public async Task a_handling_attempt_whose_timeout_the_clock_comes_closer_to_is_cancelled_at_the_very_tick_of_its_timeout()
   {
      _waitForCancellation = true;
      var advanced = _clock.AdvanceBeforeTimerCounts(HandlingAttemptTimeout, TimeSpan.FromSeconds(15));
      await SendAsync(new KeyedOutsideStep(1, key: null));
      await AwaitAsync(advanced);
      await AwaitPassedAsync(_handlingAttemptStarted);
      _clock.SetUtcNow(Start + HandlingAttemptTimeout - OneTick);
      _handlingAttemptCancelled.Passed.Must().Be(0);
      _clock.SetUtcNow(Start + HandlingAttemptTimeout);
      await AwaitPassedAsync(_handlingAttemptCancelled);
      await _host.AwaitHandlingFailureAsync<KeyedOutsideStep>();
   }

   [PCT] public async Task a_retry_in_its_ordering_partition_whose_time_the_clock_reaches_is_made()
   {
      _failuresLeft = 1;
      var advanced = _clock.AdvanceBeforeTimerCounts(NonTransactionalRetryDelay, NonTransactionalRetryDelay);
      await SendAsync(new KeyedOutsideStep(1, "key"));
      await AwaitAsync(advanced);
      await AwaitPassedAsync(_tommandHandled);
   }

   [PCT] public async Task a_retry_in_its_ordering_partition_that_the_clock_comes_closer_to_is_made_at_the_very_tick_it_is_due()
   {
      _failuresLeft = 1;
      var advanced = _clock.AdvanceBeforeTimerCounts(NonTransactionalRetryDelay, TimeSpan.FromSeconds(15));
      await SendAsync(new KeyedOutsideStep(1, "key"));
      await AwaitAsync(advanced);
      _clock.SetUtcNow(Start + NonTransactionalRetryDelay);
      await AwaitPassedAsync(_tommandHandled);
   }

   [PCT] public async Task a_transactional_retry_whose_time_the_clock_reaches_is_made()
   {
      _failuresLeft = 3;
      var advanced = _clock.AdvanceBeforeTimerCounts(FirstTransactionalRetryDelay, FirstTransactionalRetryDelay);
      await SendAsync(new KeyedStep(1, key: null));
      await AwaitAsync(advanced);
      await AwaitPassedAsync(_tommandHandled);
   }

   [PCT] public async Task a_transactional_retry_that_the_clock_comes_closer_to_is_made_at_the_very_tick_it_is_due()
   {
      _failuresLeft = 3;
      var advanced = _clock.AdvanceBeforeTimerCounts(FirstTransactionalRetryDelay, TimeSpan.FromSeconds(0.4));
      await SendAsync(new KeyedStep(1, key: null));
      await AwaitAsync(advanced);
      _clock.SetUtcNow(Start + FirstTransactionalRetryDelay);
      await AwaitPassedAsync(_tommandHandled);
   }

   ///<summary>Publishes a tevent scheduled <see cref="SchedulingDelay"/> from <see cref="Start"/>.</summary>
   async Task ScheduleTeventAsync() => await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork =>
      unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAtAsync(new NumberedExactlyOnceTevent(1), Start + SchedulingDelay));

   async Task AssertPublishedAtItsVeryTickAsync()
   {
      _clock.SetUtcNow(Start + SchedulingDelay - OneTick);
      await _host.AwaitNoTessagesInFlightAsync(); //Had the tevent been taken as due, its publication would be in flight.
      _teventHandled.Passed.Must().Be(0);
      _clock.SetUtcNow(Start + SchedulingDelay);
      await AwaitPassedAsync(_teventHandled);
   }

   async Task SendAsync(IAtLeastOnceTommand tommand) => await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork =>
      unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand, CancellationToken.None));

   static async Task AwaitAsync(Task task) => await task.WaitAsync(HandlingTimeout.Value);

   static async Task AwaitPassedAsync(IThreadGate gate) => await gate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);

   async Task<TommandHandlerResult> RunAsync(KeyedOutsideStep _, ITommandHandlingAttempt attempt)
   {
      await _handlingAttemptStarted.AwaitPassThroughAsync(CancellationToken.None);
      if(_waitForCancellation) await WaitForCancellationAsync(attempt.CancellationToken);
      await HandleAsync();
      return new TommandHandlerResult();
   }

   async Task WaitForCancellationAsync(CancellationToken cancellationToken)
   {
      try { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); }
      finally { await _handlingAttemptCancelled.AwaitPassThroughAsync(CancellationToken.None); }
   }

   async Task HandleAsync()
   {
      if(Interlocked.Decrement(ref _failuresLeft) >= 0) throw new IntentionalFailureException();
      await _tommandHandled.AwaitPassThroughAsync(CancellationToken.None);
   }

   sealed class IntentionalFailureException() : Exception("Intentional failure of a handling attempt.");

   ///<summary>Retries a failed handling attempt once, <see cref="NonTransactionalRetryDelay"/> after it, and gives up on one that timed out.</summary>
   sealed class RetryAfterWait : IRetryPolicy<KeyedOutsideStep>
   {
      public ITommandRetryDecision Decide(KeyedOutsideStep tommand, IFailedTommandHandlingAttempt failedAttempt) =>
         failedAttempt.TimedOut ? ITommandRetryDecision.GiveUp : ITommandRetryDecision.RetryAfter(NonTransactionalRetryDelay);
   }

   sealed class Worker(When_an_endpoints_fake_clock_advances_as_the_endpoint_sets_a_timer specification) : ExactlyOnceEndpointDeclaration<Worker>, IEndpointIdentity
   {
      readonly When_an_endpoints_fake_clock_advances_as_the_endpoint_sets_a_timer _specification = specification;
      public static string Name => "WorkerOnARacedClock";
      public static EndpointId Id { get; } = new(Guid.Parse("8f0c3a52-6d1e-4b97-b2a4-93e57d10c6fe"));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.PartitionHandlingOrderBy(tessage => tessage is KeyedOutsideStep { Key: {} key } ? OrderingPartitionId.FromName(key) : null)
                 .Registrar.Register(Singleton.For<TimeProvider>().Instance(_specification._clock));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
         registrar.ForTommand<KeyedOutsideStep, ITommandHandlingAttempt>(_specification.RunAsync, new TommandExecutionPolicy<KeyedOutsideStep>
         {
            HandlingAttemptTimeout = HandlingAttemptTimeout, MaximumConcurrentHandlingAttempts = 1, RetryPolicy = new RetryAfterWait()
         });

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((KeyedStep _, IUnitOfWorkResolver _) => _specification.HandleAsync());

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((INumberTevent.Published _, IUnitOfWorkResolver unitOfWork) =>
            unitOfWork.OnCommittedSuccessfully(() => _specification._teventHandled.AwaitPassThrough()));
   }
}
