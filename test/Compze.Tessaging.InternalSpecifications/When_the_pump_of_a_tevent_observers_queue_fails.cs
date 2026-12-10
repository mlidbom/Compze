using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;


namespace Compze.Tessaging.InternalSpecifications;

///<summary>The pump of an observer's queue fails outside the observer's call when what it reports to after the call throws: here, a<br/>
/// tracker of tessages in flight that throws once. Nothing a consumer does can fail a pump, so only a specification of internals can.</summary>
public class When_the_pump_of_a_tevent_observers_queue_fails
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   [PCT] public async Task the_endpoint_stops_on_it_completing_its_stop_so_that_its_next_process_claims_it_once_it_is_disposed()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      await using var host = CurrentTestsEndpointHost.Create(root);
      var observer = new HeldObserver();
      var endpoint = host.RegisterEndpoint(new ObservingEndpoint(observer, new TrackerThatThrowsOnTheFirstObservationDispatched()));
      await host.StartAsync();

      var publisher = endpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>();
      await publisher.PublishAsync(new SequencedBestEffortTevent { SequenceNumber = 1 });
      await observer.Entered.Task.WaitAsync(Patience);
      await publisher.PublishAsync(new SequencedBestEffortTevent { SequenceNumber = 2 });
      await publisher.PublishAsync(new SequencedBestEffortTevent { SequenceNumber = 3 });
      observer.Release.SetResult();

      var failure = await host.AwaitFatalStopOfAsync(endpoint, Patience);
      failure.Flatten().InnerExceptions.Must().Satisfy(it => it is [TaskRunnerException]);
      failure.Flatten().InnerExceptions[0].InnerException!.Message.Must().Contain(nameof(ISequencedBestEffortTevent)).Contain("dropped the 2 observations");
      observer.ObservedSequenceNumbers.Must().SequenceEqual([1]);

      //Disposing it doesn't throw the fatal failure again, which Stopped reported, and releases the process lock, last.
      await host.DisposeAsync();
      await using var successorHost = CurrentTestsEndpointHost.Create(root);
      successorHost.RegisterEndpoint(new ObservingEndpoint(new HeldObserver(), new NullOpTessagesInFlightTracker()));
      await successorHost.StartAsync();
   }

   sealed class HeldObserver
   {
      internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal ConcurrentQueue<int> ObservedSequenceNumbers { get; } = new();

      internal void Register(ITeventObservationRegistrar observe) =>
         observe.ForTevent<ISequencedBestEffortTevent>(async (tevent, _) =>
         {
            ObservedSequenceNumbers.Enqueue(tevent.SequenceNumber);
            Entered.TrySetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(45));
         });
   }

   sealed class TrackerThatThrowsOnTheFirstObservationDispatched : NullOpTessagesInFlightTracker, ITessagesInFlightTracker
   {
      int _observationsDispatched;

      void ITessagesInFlightTracker.TeventObservationDispatched(Type wrapperTeventType)
      {
         if(Interlocked.Increment(ref _observationsDispatched) == 1) throw new InvalidOperationException("The tracker fails as the first observation is dispatched.");
      }
   }

   sealed class ObservingEndpoint : ExactlyOnceEndpointDeclaration<ObservingEndpoint>, IEndpointIdentity
   {
      readonly HeldObserver _observer;
      readonly ITessagesInFlightTracker _tracker;

      internal ObservingEndpoint(HeldObserver observer, ITessagesInFlightTracker tracker)
      {
         _observer = observer;
         _tracker = tracker;
      }

      public static string Name => "ObservesThroughAFailingPump";
      public static EndpointId Id { get; } = new(Guid.Parse("0f6a3d52-8b1e-4c7d-9a45-e2b7c1d08f63"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
      protected override void ObserveTevents(ITeventObservationRegistrar observe) => _observer.Register(observe);
      ///<summary>The declaration's own tracker replaces the testing host's, which the environment gave the endpoint before it.</summary>
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.TrackTessagesInFlightWith(_tracker);
   }
}
