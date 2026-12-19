using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The engine's stop (<see cref="ILocalTessagingEngine.StopAsync"/>) closes it to every unit of work that would begin publishing,<br/>
/// and waits for those that began before: what they commit is observed before the stop completes.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public class when_the_engine_stops_while_a_unit_of_work_that_has_published_a_tevent_has_not_committed : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly IThreadGate _gateAfterPublishing = IThreadGate.NewClosed(WaitTimeout.Seconds(30), nameof(_gateAfterPublishing));
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      bool _theStopCompletedWhileTheUnitOfWorkWasHeld;
      InvalidOperationException? _refusalOfAUnitOfWorkThatWouldBeginPublishingDuringTheStop;
      int[] _observedWhenTheStopCompleted = [];

      public when_the_engine_stops_while_a_unit_of_work_that_has_published_a_tevent_has_not_committed() =>
         ComposeContainerWithEngine(engine => engine.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) => _observedSequenceNumbers.Enqueue(tevent.SequenceNumber))));

      protected override async Task InitializeAsyncInternal()
      {
         var publishing = Task.Run(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyNumberedTevent(1));
            _gateAfterPublishing.AwaitPassThrough();
         }));
         await _gateAfterPublishing.AwaitQueueLengthEqualToAsync(1);

         var stopping = Container.RootResolver.Resolve<ILocalTessagingEngine>().StopAsync();
         var observedWhenTheStopCompleted = stopping.ContinueWith(_ => _observedSequenceNumbers.ToArray(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
         //Time enough for a stop that didn't wait for the unit of work to complete.
         _theStopCompletedWhileTheUnitOfWorkWasHeld = await stopping.CompletesWithinAsync(TimeSpan.FromMilliseconds(500));
         try { Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyNumberedTevent(2))); }
         catch(InvalidOperationException refusal) { _refusalOfAUnitOfWorkThatWouldBeginPublishingDuringTheStop = refusal; }

         _gateAfterPublishing.Open();
         await publishing;
         await stopping;
         _observedWhenTheStopCompleted = await observedWhenTheStopCompleted;
      }

      [PCT] public void the_stop_does_not_complete_while_the_unit_of_work_is_held() => _theStopCompletedWhileTheUnitOfWorkWasHeld.Must().BeFalse();

      [PCT] public void a_unit_of_work_that_would_begin_publishing_during_the_stop_is_refused_stating_that_the_engine_is_stopping() =>
         _refusalOfAUnitOfWorkThatWouldBeginPublishingDuringTheStop.Must().NotBeNull().Actual.Message.Must().Contain("is stopping");

      [PCT] public void the_tevent_the_held_unit_of_work_published_is_observed_before_the_stop_completes() =>
         _observedWhenTheStopCompleted.Must().SequenceEqual([1]);
   }

   ///<summary>The stop would wait for the unit of work it runs in, which can't end before the stop does.</summary>
   public class when_the_engine_is_stopped_in_a_unit_of_work_that_has_published_a_tevent : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      bool _theStopHadFailedWhenItReturned;
      string _theStopsFailure = "";
      int[] _observedOnceNoTessageIsInFlight = [];

      public when_the_engine_is_stopped_in_a_unit_of_work_that_has_published_a_tevent()
      {
         ComposeContainerWithEngine(engine => engine.ObserveTevents(observe => observe.ForTevent((IMyNumberTevent.Published tevent) => _observedSequenceNumbers.Enqueue(tevent.SequenceNumber))));
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MyNumberedTevent(1));
            var stopping = Container.RootResolver.Resolve<ILocalTessagingEngine>().StopAsync();
            _theStopHadFailedWhenItReturned = stopping.IsFaulted;
            _theStopsFailure = stopping.Exception?.InnerException?.Message ?? "";
         });
      }

      protected override async Task InitializeAsyncInternal()
      {
         await Container.RootResolver.Resolve<ILocalTessagingEngine>().AwaitNoTessagesInFlightAsync();
         _observedOnceNoTessageIsInFlight = [.._observedSequenceNumbers];
      }

      [PCT] public void the_stop_has_failed_when_it_returns() => _theStopHadFailedWhenItReturned.Must().BeTrue();

      [PCT] public void its_failure_says_that_it_could_never_complete_as_it_would_wait_for_the_unit_of_work_it_runs_in() =>
         _theStopsFailure.Must().Contain("was called in a unit of work that has published or sent through the engine, so it could never complete");

      [PCT] public void the_engine_goes_on_running_so_the_tevent_the_unit_of_work_committed_is_observed() =>
         _observedOnceNoTessageIsInFlight.Must().SequenceEqual([1]);
   }
}
