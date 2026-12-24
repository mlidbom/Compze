using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Engine;

///<summary>Container disposal requires the application to stop the engine first. It fails if the engine is still running.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   ///<summary>Each observation takes two seconds, and the disposal begins once the first is under way, so the other four are still<br/>
   /// queued when the disposal reaches the observers.</summary>
   public class when_the_container_is_disposed_without_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly IThreadGate _observerCalls = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_observerCalls));
      readonly DisposalRecorder _preEngineComponent;
      Exception _disposalFailure = null!;

      public when_the_container_is_disposed_without_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe()
      {
         ComposeContainerWithEngine(components => components.Register(Singleton.For<DisposalRecorder>().CreatedBy(() => new DisposalRecorder())),
                                    engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published _) =>
                                    {
                                       await _observerCalls.AwaitPassThroughAsync();
                                       await Task.Delay(TimeSpan.FromSeconds(2));
                                    })));
         _preEngineComponent = Container.RootResolver.Resolve<DisposalRecorder>();
         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }
      }

      protected override async Task InitializeAsyncInternal()
      {
         await _observerCalls.AwaitPassedThroughCountEqualToAsync(1);
         _disposalFailure = (await InvokingAsync(DisposeContainerAsync).Must().ThrowAsync<Exception>()).Which;
      }

      [PCT] public void the_disposal_throws_saying_that_the_engine_was_disposed_before_it_had_stopped() =>
         _disposalFailure.ToString().Must().Contain("was disposed before it had stopped");

      [PCT] public void the_disposal_throws_saying_to_stop_the_engine_first() =>
         _disposalFailure.ToString().Must().Contain($"Stop it first, with {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}");

      [PCT] public void the_disposal_throws_saying_that_tevent_observations_the_observers_had_yet_to_make_were_dropped() =>
         _disposalFailure.ToString().Must().Contain("tevent observations its observers had yet to make were dropped");

      [PCT] public void the_container_disposes_a_component_created_before_the_engine_all_the_same() =>
         _preEngineComponent.IsDisposed.Must().BeTrue();
   }

   public class when_the_container_is_disposed_after_publishing_but_before_commit : Given_a_container_composing_a_LocalTessagingEngine
   {
      bool _cleanupRan;
      InvalidOperationException _failureAfterCommit = null!;

      public when_the_container_is_disposed_after_publishing_but_before_commit() => ComposeContainerWithEngine(_ => {});

      protected override async Task InitializeAsyncInternal()
      {
         _failureAfterCommit = (await InvokingAsync(() => Container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
         {
            await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyNumberedTevent(1));
            unitOfWork.OnCompleted(() => _cleanupRan = true);
            (await InvokingAsync(DisposeContainerAsync).Must().ThrowAsync<InvalidOperationException>()).Which.Message.Must().Contain("was disposed before it had stopped");
         })).Must().ThrowAsync<InvalidOperationException>()).Which;
      }

      [PCT] public void the_unit_of_work_reports_the_committed_tevent_that_can_no_longer_be_observed() =>
         _failureAfterCommit.Message.Must().Contain("no observer will observe").Contain(nameof(MyNumberedTevent));

      [PCT] public void cleanup_registered_after_publishing_still_runs() => _cleanupRan.Must().BeTrue();
   }

   public class when_an_idle_engine_has_not_stopped : Given_a_container_composing_a_LocalTessagingEngine
   {
      public when_an_idle_engine_has_not_stopped()
      {
         ComposeContainerWithEngine(_ => {});
         Container.RootResolver.Resolve<ILocalTessagingEngine>();
      }

      [PCT] public void synchronous_disposal_throws_saying_to_stop_the_engine_first() =>
         Invoking(DisposeContainerSynchronously).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(nameof(ILocalTessagingEngine.StopAsync));

      [PCT] public async Task asynchronous_disposal_throws_saying_to_stop_the_engine_first() =>
         (await InvokingAsync(DisposeContainerAsync).Must().ThrowAsync<InvalidOperationException>()).Which.Message.Must().Contain(nameof(ILocalTessagingEngine.StopAsync));
   }

   class DisposalRecorder : IDisposable
   {
      public bool IsDisposed { get; private set; }
      public void Dispose() => IsDisposed = true;
   }
}
