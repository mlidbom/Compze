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
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Underscore;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

public class When_an_endpoint_schedules_a_tevent : UniversalTestBase
{
   static readonly DateTime Start = new(2031, 1, 1, 0, 0, 0, DateTimeKind.Utc);
   readonly FakeTimeProvider _clock = new(Start);
   readonly FakeTimeProvider _subscriberClock = new(Start);
   readonly ConcurrentQueue<TessageId> _locallyObserved = new();
   readonly ConcurrentQueue<TessageId> _remotelyObserved = new();
   readonly TaskCompletionSource _publishedTwo = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _subscriberServingAgain = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase()).Build();
   readonly ConcurrentQueue<int> _local = new();
   readonly ConcurrentQueue<int> _remote = new();
   readonly TaskCompletionSource _remoteHandledTwo = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _failedTry = new(TaskCreationOptions.RunContinuationsAsynchronously);
   Action<INumberTevent.Published, IUnitOfWorkResolver>? _duringParticipation;
   RetryPolicy? _retryPolicy;
   TestingEndpointHost _host = null!;
   ExactlyOnceEndpoint _publisher = null!;
   ExactlyOnceEndpoint _subscriber = null!;

   //hack: flake-hunt instrumentation, never merged: a test that takes longer than SlowTest fails with what the process looked like
   //   every half second while it ran, and the first one in the process dumps it while it is still slow.
   //   The first test of the process is exempt: it starts cold, which took up to 9 s in the first hunt.
   static readonly TimeSpan SlowTest = TimeSpan.FromSeconds(6);
   static int _hasDumped;
   static int _testsStarted;
   readonly bool _isTheFirstTestOfTheProcess = Interlocked.Increment(ref _testsStarted) == 1;
   readonly System.Diagnostics.Stopwatch _sinceConstruction = System.Diagnostics.Stopwatch.StartNew();
   readonly List<string> _samples = [];
   readonly ManualResetEventSlim _isDone = new();
   Thread? _watchdog;

   void Watch()
   {
      while(!_isDone.Wait(500))
      {
         Record(Sample());
         if(!_isTheFirstTestOfTheProcess && _sinceConstruction.Elapsed > SlowTest && Environment.GetEnvironmentVariable("FLAKE_HUNT_DUMP") == "true" && Interlocked.Exchange(ref _hasDumped, 1) == 0)
            Record($"{DateTime.UtcNow:HH:mm:ss.fff} dump written: {Compze.Tests.Infrastructure.Diagnostics.TestProcessDump.Write("flake-hunt slow scheduling test").FullName}");
      }
   }

   void Record(string sample)
   {
      lock(_samples) _samples.Add(sample);
   }

   static string Sample()
   {
      using var process = System.Diagnostics.Process.GetCurrentProcess();
      return $"{DateTime.UtcNow:HH:mm:ss.fff} pool threads {ThreadPool.ThreadCount}, pending {ThreadPool.PendingWorkItemCount}, completed {ThreadPool.CompletedWorkItemCount}, "
           + $"process threads {process.Threads.Count}, process cpu {process.TotalProcessorTime.TotalMilliseconds:F0} ms, "
           + $"gc pauses {GC.GetTotalPauseDuration().TotalMilliseconds:F0} ms, gen2 collections {GC.CollectionCount(2)}";
   }

   protected override async Task InitializeAsyncInternal()
   {
      FlakeHuntSlowSqlClientOperations.EnsureSubscribed();
      _watchdog = new Thread(Watch) { IsBackground = true, Name = "flake-hunt watchdog" };
      _watchdog.Start();
      BuildHost();
      await _publisher.StartAsync();
   }

   void BuildHost()
   {
      _host = CurrentTestsEndpointHost.Create(_root);
      _publisher = _host.RegisterEndpoint(new Publisher(this));
      _subscriber = _host.RegisterEndpoint(new Subscriber(this));
   }

   async Task StartSubscriberAsync()
   {
      await _subscriber.StartAsync();
      await _host.AwaitEndpointsHaveMetEachOtherAsync();
   }

   Task InPublishingUnitOfWork(Func<IUnitOfWorkTeventPublisher, Task> work) =>
      _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(it => work(it.Resolve<IUnitOfWorkTeventPublisher>()));

   void ScheduleSynchronously(int number, DateTime earliest) =>
      _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(it =>
         it.Resolve<IUnitOfWorkTeventPublisher>().PublishAt(new NumberedExactlyOnceTevent(number), earliest));

   [PCT] public async Task it_publishes_to_a_subscriber_that_joined_after_scheduling_at_the_first_clock_reading_that_reaches_the_requested_tick()
   {
      var due = Start.AddHours(1).AddTicks(1);
      ScheduleSynchronously(3, Start.AddDays(1));
      await InPublishingUnitOfWork(publisher => publisher.PublishAtAsync(new NumberedExactlyOnceTevent(2), due));
      await StartSubscriberAsync();
      _clock.SetUtcNow(due.AddTicks(-1));
      await InPublishingUnitOfWork(publisher => publisher.PublishAsync(new NumberedExactlyOnceTevent(1)));
      _local.ToArray().Must().SequenceEqual([1]);
      _clock.SetUtcNow(due);
      await _host.DisposeAsync(); //Waits for the publication and the resulting deliveries.
      _local.ToArray().Must().SequenceEqual([1, 2]);
      _remote.ToArray().Must().SequenceEqual([1, 2]);
   }

   [PCT] public async Task a_rolled_back_schedule_is_absent_and_a_committed_schedule_survives_the_publisher_being_down_at_its_due_time()
   {
      await StartSubscriberAsync();
      await InvokingAsync(() => InPublishingUnitOfWork(async publisher =>
      {
         await publisher.PublishAtAsync(new NumberedExactlyOnceTevent(1), Start.AddMinutes(1));
         throw new RollBackTheScheduleException();
      })).Must().ThrowAsync<RollBackTheScheduleException>();
      await InPublishingUnitOfWork(publisher => publisher.PublishAtAsync(new NumberedExactlyOnceTevent(2), Start.AddMinutes(1)));
      await _host.DisposeAsync();
      _clock.SetUtcNow(Start.AddDays(1));
      _local.ToArray().Must().BeEmpty();
      _remote.ToArray().Must().BeEmpty();

      BuildHost();
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveMetEachOtherAsync();
      //A remembered subscriber can still be reconnecting and loading its outbox backlog.
      await _remoteHandledTwo.Task.WaitAsync(TimeSpan.FromSeconds(30));
      await _host.DisposeAsync();
      _local.ToArray().Must().SequenceEqual([2]);
      _remote.ToArray().Must().SequenceEqual([2]);
   }

   [PCT] public async Task passing_the_deadline_while_the_scheduling_transaction_is_open_cannot_publish_until_it_commits()
   {
      await StartSubscriberAsync();
      await InPublishingUnitOfWork(async publisher =>
      {
         await publisher.PublishAtAsync(new NumberedExactlyOnceTevent(1), Start.AddMinutes(1));
         _clock.SetUtcNow(Start.AddMinutes(2));
         _local.ToArray().Must().BeEmpty();
         _remote.ToArray().Must().BeEmpty();
      });
      await _host.DisposeAsync();
      _local.ToArray().Must().SequenceEqual([1]);
      _remote.ToArray().Must().SequenceEqual([1]);
   }

   [PCT] public async Task a_failed_publication_retries_after_its_original_deadline_if_the_clock_moved_backwards_during_participation()
   {
      await StartSubscriberAsync();
      var due = Start.AddHours(1);
      _duringParticipation = (_, _) =>
      {
         _duringParticipation = null;
         _clock.AdjustTime(Start);
         throw new RollBackTheScheduleException();
      };
      await InPublishingUnitOfWork(publisher => publisher.PublishAtAsync(new NumberedExactlyOnceTevent(2), due));
      _clock.SetUtcNow(due);
      await _failedTry.Task.WaitAsync(TimeSpan.FromSeconds(30));
      await _host.DisposeAsync();
      _local.ToArray().Must().BeEmpty();
      _remote.ToArray().Must().BeEmpty();

      BuildHost();
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveMetEachOtherAsync();
      _clock.SetUtcNow(due);
      await _remoteHandledTwo.Task.WaitAsync(TimeSpan.FromSeconds(30));
      await _host.DisposeAsync();
      _local.ToArray().Must().SequenceEqual([2]);
      _remote.ToArray().Must().SequenceEqual([2]);
   }

   [PCT] public async Task an_overdue_publication_can_itself_schedule_another_tevent_during_recovery_with_no_retries()
   {
      var due = Start.AddHours(1);
      await InPublishingUnitOfWork(async publisher =>
      {
         await publisher.PublishAtAsync(new NumberedExactlyOnceTevent(1), due);
         //Recovery must admit the whole backlog before handling the first publication.
         for(var number = 3; number <= 66; number++)
            await publisher.PublishAtAsync(new NumberedExactlyOnceTevent(number), due.AddDays(1));
      });
      await _host.DisposeAsync();
      _clock.SetUtcNow(due);

      _retryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero);
      _duringParticipation = (tevent, scope) =>
      {
         if(tevent.Number == 1) scope.Resolve<IUnitOfWorkTeventPublisher>().PublishAt(new NumberedExactlyOnceTevent(2), due);
      };
      BuildHost();
      await _publisher.StartAsync();
      await _host.DisposeAsync();
      _local.ToArray().Must().SequenceEqual([1, 2]);
   }

   [PCT] public async Task more_future_publications_than_inbox_slots_leave_ordinary_publication_and_shutdown_free_to_finish()
   {
      await StartSubscriberAsync();
      await InPublishingUnitOfWork(async publisher =>
      {
         for(var number = 3; number <= 27; number++)
            await publisher.PublishAtAsync(new NumberedExactlyOnceTevent(number), Start.AddDays(1));
      });
      await InPublishingUnitOfWork(publisher => publisher.PublishAsync(new NumberedExactlyOnceTevent(2)));
      await _remoteHandledTwo.Task.WaitAsync(TimeSpan.FromSeconds(30));
      await _host.DisposeAsync();
      _local.ToArray().Must().SequenceEqual([2]);
      _remote.ToArray().Must().SequenceEqual([2]);
   }

   [PCT] public async Task a_remembered_subscriber_offline_at_publication_receives_the_original_tevent_once_when_it_returns()
   {
      await StartSubscriberAsync();
      var deadline = new NumberedExactlyOnceTevent(2);
      await InPublishingUnitOfWork(publisher => publisher.PublishAtAsync(deadline, Start.AddDays(1)));
      //Disposed, not only stopped: an exactly-once endpoint keeps its process lock until it is disposed.
      await _subscriber.DisposeAsync();
      _clock.SetUtcNow(Start.AddDays(1));
      await _publishedTwo.Task.WaitAsync(TimeSpan.FromSeconds(30));
      _remote.ToArray().Must().BeEmpty();

      _subscriber = _host.RegisterEndpoint(new Subscriber(this));
      await _subscriber.StartAsync();
      await _remoteHandledTwo.Task.WaitAsync(TimeSpan.FromSeconds(30));
      await _host.DisposeAsync();
      _locallyObserved.ToArray().Must().SequenceEqual([deadline.Id]);
      _remotelyObserved.ToArray().Must().SequenceEqual([deadline.Id]);
   }

   [PCT] public async Task a_subscriber_that_renounced_before_publication_receives_only_tevents_published_after_it_subscribes_again()
   {
      await StartSubscriberAsync();
      await InPublishingUnitOfWork(publisher => publisher.PublishAtAsync(new NumberedExactlyOnceTevent(2), Start.AddDays(1)));
      //Disposed, not only stopped: an exactly-once endpoint keeps its process lock until it is disposed.
      await _subscriber.DisposeAsync();
      var renounced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var replacement = _host.RegisterEndpoint(new SubscriberWithoutTheSubscription(renounced));
      await replacement.StartAsync();
      var sender = _publisher.ServiceLocator.Resolve<IIndependentTommandSender>();
      //Only the new advertisement serves this tommand. Its receipt witnesses the publisher learning the renunciation.
      await sender.SendAsync(new NumberedExactlyOnceTommand(1));
      await renounced.Task.WaitAsync(TimeSpan.FromSeconds(30));
      _clock.SetUtcNow(Start.AddDays(1));
      await _publishedTwo.Task.WaitAsync(TimeSpan.FromSeconds(30));
      await replacement.DisposeAsync();

      _subscriber = _host.RegisterEndpoint(new Subscriber(this));
      await _subscriber.StartAsync();
      await sender.SendAsync(new DeferredStep(1));
      await _subscriberServingAgain.Task.WaitAsync(TimeSpan.FromSeconds(30));
      await InPublishingUnitOfWork(publisher => publisher.PublishAsync(new NumberedExactlyOnceTevent(3)));
      await _host.DisposeAsync();
      _remote.ToArray().Must().SequenceEqual([3]);
   }

   [PCT] public async Task equal_deadlines_publish_each_original_identity_once_by_the_publishers_clock()
   {
      await StartSubscriberAsync();
      var first = new NumberedExactlyOnceTevent(2);
      var second = new NumberedExactlyOnceTevent(3);
      await InPublishingUnitOfWork(async publisher =>
      {
         await publisher.PublishAtAsync(first, Start.AddHours(1));
         await publisher.PublishAtAsync(second, Start.AddHours(1));
      });
      _subscriberClock.SetUtcNow(Start.AddDays(1));
      var ordinary = new NumberedExactlyOnceTevent(4);
      await InPublishingUnitOfWork(publisher => publisher.PublishAsync(ordinary));
      _local.ToArray().Must().SequenceEqual([4]);
      _clock.SetUtcNow(Start.AddHours(1));
      await _host.DisposeAsync();
      _local.Order().ToArray().Must().SequenceEqual([2, 3, 4]);
      _remote.Order().ToArray().Must().SequenceEqual([2, 3, 4]);
      _locallyObserved.Select(it => it.Value).Order().ToArray().Must().SequenceEqual(new[] { first.Id.Value, second.Id.Value, ordinary.Id.Value }.Order());
      _remotelyObserved.Select(it => it.Value).Order().ToArray().Must().SequenceEqual(new[] { first.Id.Value, second.Id.Value, ordinary.Id.Value }.Order());
   }

   [PCT] public async Task a_time_given_at_another_offset_comes_due_at_the_same_instant()
   {
      var due = new DateTimeOffset(Start).AddHours(1);
      await StartSubscriberAsync();
      await InPublishingUnitOfWork(publisher => publisher.PublishAtAsync(new NumberedExactlyOnceTevent(2), due.ToOffset(TimeSpan.FromHours(2))));
      _clock.SetUtcNow(due.AddTicks(-1));
      await InPublishingUnitOfWork(publisher => publisher.PublishAsync(new NumberedExactlyOnceTevent(1)));
      _local.ToArray().Must().SequenceEqual([1]);
      _clock.SetUtcNow(due);
      await _host.DisposeAsync(); //Waits for the publication and the resulting deliveries.
      _local.ToArray().Must().SequenceEqual([1, 2]);
   }

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         try { await _host.DisposeAsync(); }
         finally { await _root.DisposeAsync(); }
      }
      finally
      {
         _isDone.Set();
         _watchdog?.Join();
      }

      if(!_isTheFirstTestOfTheProcess && _sinceConstruction.Elapsed > SlowTest)
      {
         lock(_samples)
            throw new TimeoutException($"FLAKE-HUNT: the test took {_sinceConstruction.Elapsed.TotalSeconds:F1} s. Every half second:{Environment.NewLine}{string.Join(Environment.NewLine, _samples)}");
      }
   }

   void Participate(INumberTevent.Published tevent, IUnitOfWorkResolver scope)
   {
      scope.OnCommittedSuccessfully(() =>
      {
         _local.Enqueue(tevent.Number);
         if(tevent.Number == 2) _publishedTwo.TrySetResult();
      });
      _duringParticipation?.Invoke(tevent, scope);
   }

   sealed class RollBackTheScheduleException : Exception;

   sealed class Publisher(When_an_endpoint_schedules_a_tevent specification) : ExactlyOnceEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => "ScheduledTeventPublisher";
      public static EndpointId Id { get; } = new(Guid.Parse("54a26665-d492-4bfc-aae7-b4b030ddc976"));
      protected override RetryPolicy? RetryPolicy => specification._retryPolicy;
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(specification._clock));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent<INumberTevent.Published>(specification.Participate);
      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe
         .ForTevent<INumberTevent.Published>(tevent => specification._locallyObserved.Enqueue(tevent.Id));
      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((ITessageTryFailed _, IScopeResolver _) =>
         {
            specification._failedTry.TrySetResult();
            return Task.CompletedTask;
         });
   }

   sealed class SubscriberWithoutTheSubscription(TaskCompletionSource renounced) : ExactlyOnceEndpointDeclaration<Subscriber>
   {
      readonly TaskCompletionSource _renounced = renounced;
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((NumberedExactlyOnceTommand _, IUnitOfWorkResolver scope) => scope.OnCommittedSuccessfully(() => _renounced.TrySetResult()));
   }

   sealed class Subscriber(When_an_endpoint_schedules_a_tevent specification) : ExactlyOnceEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      public static string Name => "ScheduledTeventSubscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("d24f30ea-d1bc-47cf-8c37-1560bc479527"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(specification._subscriberClock));
      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe
         .ForTevent<INumberTevent.Published>(tevent => specification._remotelyObserved.Enqueue(tevent.Id));
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((DeferredStep _, IUnitOfWorkResolver scope) => scope.OnCommittedSuccessfully(() => specification._subscriberServingAgain.TrySetResult()));
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((INumberTevent.Published tevent, IUnitOfWorkResolver scope) =>
            scope.OnCommittedSuccessfully(() =>
            {
               specification._remote.Enqueue(tevent.Number);
               if(tevent.Number == 2) specification._remoteHandledTwo.TrySetResult();
            }));
   }
}
