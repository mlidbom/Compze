using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading;
using Compze.Tessaging.TessageBus._private.Inbox;

namespace Compze.Tessaging.Administration._private.Tevents;

///<summary>Hands the administration tevents an endpoint publishes about itself to its observers in its own process (see<br/>
/// <see cref="IAdministrationTeventObservationRegistrar"/>), without ever slowing what publishes them.</summary>
///<remarks>Publishing enqueues a factory in a bounded <see cref="DroppingDispatchQueue{TItem}"/> without blocking.<br/>
/// Its pump formats the exception and creates the typed tevent before dispatching it to a bounded queue per observer.<br/>
/// A slow observer can fill only its own queue. Drops in either queue trigger <see cref="IAdministrationTeventsDropped"/>.<br/>
/// The endpoint waits for inbox handling attempts to finish before draining the queues, while the container<br/>
/// can still supply observer scopes.</remarks>
sealed partial class AdministrationTeventDispatcher
{
   readonly InboxClock _clock;

   readonly EndpointId _endpointId;
   readonly IReadOnlyList<ObserverQueue> _observerQueues;
   readonly DroppingDispatchQueue<Func<IAdministrationTevent>> _published;
   volatile bool _hasStopped;

   internal static void RegisterWith(IComponentRegistrar registrar, IReadOnlyList<AdministrationTeventObserver> observers) =>
      registrar.Register(Singleton.For<AdministrationTeventDispatcher>()
                                  .CreatedBy((EndpointId endpointId, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITaskRunner taskRunner, AdministrationSettings settings, InboxClock clock)
                                                => new AdministrationTeventDispatcher(endpointId, observers, scopeFactory, backgroundExceptionReporter, taskRunner, settings, clock)));

   AdministrationTeventDispatcher(EndpointId endpointId, IReadOnlyList<AdministrationTeventObserver> observers, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITaskRunner taskRunner, AdministrationSettings settings, InboxClock clock)
   {
      _endpointId = endpointId;
      _clock = clock;
      _observerQueues = [..observers.Select(observer => new ObserverQueue(observer, endpointId, scopeFactory, backgroundExceptionReporter, taskRunner, settings.TeventQueueCapacity))];
      _published = new DroppingDispatchQueue<Func<IAdministrationTevent>>("Administration tevent publishing", settings.TeventQueueCapacity, DispatchToObserversAsync,
                                                                          onItemsDropped: readFromUtc =>
                                                                          {
                                                                             NotifyTeventsDropped(readFromUtc);
                                                                             return Task.CompletedTask;
                                                                          },
                                                                          backgroundExceptionReporter, taskRunner);
   }

   ///<summary>Publishes that a handling attempt for <paramref name="tessage"/> failed with <paramref name="failure"/>: <see cref="ITessageHandlingAttemptFailed"/>.</summary>
   internal void PublishTessageHandlingAttemptFailed(FailingTessage tessage, Exception failure) =>
      Publish(_clock.UtcNowToStore, () => TessageHandlingAttemptFailed.Create(_endpointId, tessage, failure));

   ///<summary>Publishes that <paramref name="tessage"/> was marked failed at <paramref name="markedFailedUtc"/>, its last handling attempt having<br/>
   /// failed with <paramref name="lastFailure"/>: <see cref="ITessageMarkedFailed"/>.</summary>
   internal void PublishTessageMarkedFailed(FailingTessage tessage, DateTime markedFailedUtc, Exception lastFailure) =>
      Publish(markedFailedUtc, () => TessageMarkedFailed.Create(_endpointId, tessage, markedFailedUtc, lastFailure));

   ///<summary>Publishes the terminal failure a retry policy has just decided from the recorded failure.</summary>
   internal void PublishTessageMarkedFailed(FailingTessage tessage, DateTime markedFailedUtc, HandlingFailure lastFailure) =>
      Publish(markedFailedUtc, () => TessageMarkedFailed.Create(_endpointId, tessage, markedFailedUtc, lastFailure));

   ///<summary>Whether anything observes the endpoint's administration tevents: when nothing does, nothing is worth reading to<br/>
   /// publish one.</summary>
   internal bool HasObservers => _observerQueues.Count > 0;

   ///<summary>Publishes again that <paramref name="tessage"/> was marked failed at <paramref name="markedFailedUtc"/>, its last handling attempt<br/>
   /// having failed with <paramref name="lastFailure"/>, as the record holds them: <see cref="ITessageMarkedFailed"/>. Waits for room<br/>
   /// in the publishing queue rather than drop it, so call it off every path that must not wait.</summary>
   internal async Task RepublishTessageMarkedFailedAsync(FailingTessage tessage, DateTime markedFailedUtc, HandlingFailure lastFailure, CancellationToken cancellationToken)
   {
      if(!HasObservers || _hasStopped) return;
      await _published.EnqueueWhenCapacityAvailableAsync(() => TessageMarkedFailed.Create(_endpointId, tessage, markedFailedUtc, lastFailure), markedFailedUtc, cancellationToken).caf();
   }

   void Publish(DateTime readFromUtc, Func<IAdministrationTevent> createTevent)
   {
      if(!HasObservers || _hasStopped) return;
      _published.TryEnqueue(createTevent, readFromUtc);
   }

   Task DispatchToObserversAsync(Func<IAdministrationTevent> createTevent, DateTime readFromUtc)
   {
      var tevent = createTevent();
      var hasDroppedTevents = false;
      foreach(var observerQueue in _observerQueues.Where(it => it.Observes(tevent)))
         hasDroppedTevents |= !observerQueue.TryEnqueue(tevent, readFromUtc);

      if(hasDroppedTevents) NotifyTeventsDropped(readFromUtc);
      return Task.CompletedTask;
   }

   //If this notification also overflows the queue, the queue notifies its observer when capacity becomes available.
   void NotifyTeventsDropped(DateTime readFromUtc)
   {
      var teventsDropped = new AdministrationTeventsDropped(_endpointId, readFromUtc);
      foreach(var observerQueue in _observerQueues.Where(it => it.Observes(teventsDropped)))
         observerQueue.TryEnqueue(teventsDropped, readFromUtc);
   }

   ///<summary>Stops the dispatch and drains its queues: no tevent published from now on is dispatched, and every one published<br/>
   /// before has reached its observers once this returns. The endpoint bounds its stop attempt while this join continues. Called by<br/>
   /// the endpoint's stop, once its inbox has drained and stopped republishing, while its container still serves the observers<br/>
   /// their scopes.</summary>
   internal async Task StopAsync()
   {
      _hasStopped = true;
      //Observers publish no administration tevents, so once the published tevents have reached the observers' queues, nothing
      //more enters those queues.
      await _published.AwaitDrainedAsync(WaitTimeout.Infinite).caf();
      foreach(var observerQueue in _observerQueues) await observerQueue.AwaitDrainedAsync(WaitTimeout.Infinite).caf();
   }
}
