using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The caller's token ends a wait for the engine's observers (<see cref="ILocalTessagingEngine.AwaitNoTessagesInFlightAsync"/><br/>
/// and <see cref="ILocalTessagingEngine.StopAsync"/>) without ending what the observers do: an observer goes on with the<br/>
/// components of its scope, and a later wait waits for it.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public abstract class with_an_observer_held_while_observing_the_first_of_its_tevents : Given_a_container_composing_a_LocalTessagingEngine
   {
      static readonly TimeSpan Promptly = TimeSpan.FromSeconds(10);
      readonly IThreadGate _observerGate = IThreadGate.NewClosed(WaitTimeout.Seconds(10), nameof(_observerGate));
      protected ConcurrentQueue<string> WhatTheObserverDidWithAComponentOfItsScope { get; } = [];

      protected with_an_observer_held_while_observing_the_first_of_its_tevents() =>
         ComposeContainerWithEngine(components => components.Register(Scoped.For<ComponentOfTheObserversScope>().CreatedBy(() => new ComponentOfTheObserversScope())),
                                    engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberedTevent tevent, IScopeResolver scope) =>
                                    {
                                       await _observerGate.AwaitPassThroughAsync();
                                       WhatTheObserverDidWithAComponentOfItsScope.Enqueue(scope.Resolve<ComponentOfTheObserversScope>().Describe(tevent));
                                    })));

      ///<summary>Publishes the first tevent, and returns once the observer is held observing it.</summary>
      protected async Task PublishTheFirstTeventAndAwaitTheObserverHeldAsync()
      {
         PublishInAUnitOfWork(new MyNumberedTevent(1));
         await _observerGate.AwaitQueueLengthEqualToAsync(1);
      }

      ///<summary>Cancels a wait the moment it has begun, and returns its status once it has ended, or <see cref="Promptly"/> later.</summary>
      protected static async Task<TaskStatus> StatusOfAWaitCancelledAsItBeginsAsync(Func<CancellationToken, Task> wait)
      {
         using var cancellation = new CancellationTokenSource();
         var waiting = wait(cancellation.Token);
         await cancellation.CancelAsync();
         //Its status shows a wait still running as well as one that ended.
         try { await waiting.WaitAsync(Promptly); }
         catch(Exception exception) when(exception is OperationCanceledException or TimeoutException) {}
         return waiting.Status;
      }

      protected void ReleaseTheObserver() => _observerGate.Open();

      sealed class ComponentOfTheObserversScope
      {
         internal string Describe(IMyNumberedTevent tevent) => $"observed {tevent.SequenceNumber}";
      }
   }

   public class after_cancelling_a_wait_for_no_tessages_in_flight_while_the_observer_is_held : with_an_observer_held_while_observing_the_first_of_its_tevents
   {
      TaskStatus _cancelledWait;
      string[] _doneWhenALaterWaitCompleted = [];

      protected override async Task InitializeAsyncInternal()
      {
         await PublishTheFirstTeventAndAwaitTheObserverHeldAsync();
         _cancelledWait = await StatusOfAWaitCancelledAsItBeginsAsync(Engine.AwaitNoTessagesInFlightAsync);
         ReleaseTheObserver();
         await Engine.AwaitNoTessagesInFlightAsync();
         _doneWhenALaterWaitCompleted = [..WhatTheObserverDidWithAComponentOfItsScope];
      }

      [PCT] public void the_wait_ends_cancelled_while_the_observer_is_still_held() => _cancelledWait.Must().Be(TaskStatus.Canceled);

      [PCT] public void the_observer_goes_on_with_a_component_of_its_scope_and_a_later_wait_completes_once_it_has() =>
         _doneWhenALaterWaitCompleted.Must().SequenceEqual(["observed 1"]);
   }

   public class after_cancelling_a_stop_of_the_engine_while_the_observer_is_held : with_an_observer_held_while_observing_the_first_of_its_tevents
   {
      TaskStatus _cancelledStop;
      string[] _doneWhenALaterStopCompleted = [];

      protected override async Task InitializeAsyncInternal()
      {
         await PublishTheFirstTeventAndAwaitTheObserverHeldAsync();
         _cancelledStop = await StatusOfAWaitCancelledAsItBeginsAsync(Engine.StopAsync);
         ReleaseTheObserver();
         PublishInAUnitOfWork(new MyNumberedTevent(2));
         await Engine.StopAsync();
         _doneWhenALaterStopCompleted = [..WhatTheObserverDidWithAComponentOfItsScope];
      }

      [PCT] public void the_stop_ends_cancelled_while_the_observer_is_still_held() => _cancelledStop.Must().Be(TaskStatus.Canceled);

      [PCT] public void the_engine_goes_on_publishing_and_a_later_stop_completes_once_the_observer_has_observed_every_tevent() =>
         _doneWhenALaterStopCompleted.Must().SequenceEqual(["observed 1", "observed 2"]);
   }
}
