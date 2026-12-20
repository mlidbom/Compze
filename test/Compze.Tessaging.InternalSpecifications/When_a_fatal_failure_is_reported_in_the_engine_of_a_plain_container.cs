using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tessaging.InternalSpecifications;

///<summary>A failure in the engine's own machinery that it can't go on from, such as the queue of an observer failing outside the<br/>
/// observer's call, is reported to <see cref="FatalFailures"/>. Nothing a consumer does can cause one, so only a specification of<br/>
/// internals can report one. The engine of a plain container stops on it, as an endpoint does.</summary>
public class When_a_fatal_failure_is_reported_in_the_engine_of_a_plain_container : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);
   readonly IOException _fatalFailure = new("The engine's own machinery failed.");
   readonly ConcurrentQueue<int> _observedSequenceNumbers = new();
   readonly IDependencyInjectionContainer _container;
   Exception? _stoppedException;
   InvalidOperationException? _subsequentPublicationRejection;
   Exception? _drainException;
   Exception? _subsequentStopException;
   Exception? _containerDisposalException;

   public When_a_fatal_failure_is_reported_in_the_engine_of_a_plain_container()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.LocalTessagingEngine(engine => engine.ObserveTevents(observe => observe.ForTevent((INumberTevent.Published tevent) => _observedSequenceNumbers.Enqueue(tevent.SequenceNumber))));
      _container = builder.Build();
   }

   ILocalTessagingEngine Engine => _container.RootResolver.Resolve<ILocalTessagingEngine>();

   void Publish(int sequenceNumber) => _container.RootResolver.Resolve<IIndependentTeventPublisher>().Publish(new SequencedBestEffortTevent { SequenceNumber = sequenceNumber });

   protected override async Task InitializeAsyncInternal()
   {
      Publish(1);
      await Engine.AwaitNoTessagesInFlightAsync();
      _container.RootResolver.Resolve<FatalFailures>().Report(_fatalFailure);
      _stoppedException = await FailureOf(() => Engine.Stopped.WaitAsync(TestTimeout));

      try { Publish(2); }
      catch(InvalidOperationException rejection) { _subsequentPublicationRejection = rejection; }

      _drainException = await FailureOf(() => Engine.AwaitNoTessagesInFlightAsync());
      _subsequentStopException = await FailureOf(() => Engine.StopAsync());
      _containerDisposalException = await FailureOf(() => _container.DisposeAsync().AsTask());
   }

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   static async Task<Exception?> FailureOf(Func<Task> action)
   {
      var task = action();
      await Task.WhenAny(task);
      return task.Exception?.InnerException;
   }

   [PCT] public void its_Stopped_task_faults_with_the_fatal_failure() =>
      _stoppedException.Must().Satisfy(it => it is StoppedOnFatalFailureException stop && stop.Flatten().InnerExceptions.Contains(_fatalFailure));

   [PCT] public void a_unit_of_work_that_would_start_publishing_afterwards_is_rejected_naming_the_engine() =>
      _subsequentPublicationRejection.Must().NotBeNull().Actual.Message.Must().Contain("The LocalTessagingEngine of the container has stopped");

   [PCT] public void a_wait_for_no_tessages_in_flight_throws_the_fatal_stop() => _drainException.Must().Be(_stoppedException);

   [PCT] public void a_stop_afterwards_throws_the_fatal_stop() => _subsequentStopException.Must().Be(_stoppedException);

   [PCT] public void disposing_the_container_throws_nothing_more() => _containerDisposalException.Must().BeNull();

   [PCT] public void the_observer_has_observed_the_tevent_committed_before_the_failure() => _observedSequenceNumbers.Must().SequenceEqual([1]);
}
