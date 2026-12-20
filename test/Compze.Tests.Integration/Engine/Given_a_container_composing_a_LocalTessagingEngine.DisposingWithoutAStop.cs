using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The application stops the engine before it disposes the container: the container's disposal doesn't stop it, and refuses<br/>
/// loudly when it hasn't stopped.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   ///<summary>Each observation takes two seconds, and the disposal begins once the first is under way, so the other four are still<br/>
   /// queued when the disposal reaches the observers.</summary>
   public class when_the_container_is_disposed_without_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe : Given_a_container_composing_a_LocalTessagingEngine
   {
      readonly IThreadGate _observersCalls = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_observersCalls));
      readonly DisposalRecorder _componentCreatedBeforeTheEngine;
      Exception _failureOfTheDisposal = null!;

      public when_the_container_is_disposed_without_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe()
      {
         ComposeContainerWithEngine(components => components.Register(Singleton.For<DisposalRecorder>().CreatedBy(() => new DisposalRecorder())),
                                    engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published _) =>
                                    {
                                       await _observersCalls.AwaitPassThroughAsync();
                                       await Task.Delay(TimeSpan.FromSeconds(2));
                                    })));
         _componentCreatedBeforeTheEngine = Container.RootResolver.Resolve<DisposalRecorder>();
         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }
      }

      protected override async Task InitializeAsyncInternal()
      {
         await _observersCalls.AwaitPassedThroughCountEqualToAsync(1);
         _failureOfTheDisposal = (await InvokingAsync(DisposeTheContainerAsync).Must().ThrowAsync<Exception>()).Which;
      }

      [PCT] public void the_disposal_throws_saying_that_the_engine_was_disposed_before_it_had_stopped() =>
         _failureOfTheDisposal.ToString().Must().Contain("was disposed before it had stopped");

      [PCT] public void the_disposal_throws_saying_to_stop_the_engine_first() =>
         _failureOfTheDisposal.ToString().Must().Contain($"Stop it first, with {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}");

      [PCT] public void the_disposal_throws_saying_that_tevent_observations_the_observers_had_yet_to_make_were_dropped() =>
         _failureOfTheDisposal.ToString().Must().Contain("tevent observations its observers had yet to make were dropped");

      [PCT] public void the_container_disposes_a_component_created_before_the_engine_all_the_same() =>
         _componentCreatedBeforeTheEngine.IsDisposed.Must().BeTrue();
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
            (await InvokingAsync(DisposeTheContainerAsync).Must().ThrowAsync<InvalidOperationException>()).Which.Message.Must().Contain("was disposed before it had stopped");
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
         Invoking(DisposeTheContainerSynchronously).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(nameof(ILocalTessagingEngine.StopAsync));

      [PCT] public async Task asynchronous_disposal_throws_saying_to_stop_the_engine_first() =>
         (await InvokingAsync(DisposeTheContainerAsync).Must().ThrowAsync<InvalidOperationException>()).Which.Message.Must().Contain(nameof(ILocalTessagingEngine.StopAsync));
   }

   class DisposalRecorder : IDisposable
   {
      public bool IsDisposed { get; private set; }
      public void Dispose() => IsDisposed = true;
   }
}
