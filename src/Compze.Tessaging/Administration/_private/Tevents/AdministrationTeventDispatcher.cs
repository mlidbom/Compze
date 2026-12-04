using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Threading;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Internals.SystemCE;

namespace Compze.Tessaging.Administration._private.Tevents;

///<summary>Hands the administration tevents an endpoint publishes about itself to its observers in its own process (see<br/>
/// <see cref="IAdministrationTeventObservationRegistrar"/>), without ever slowing what publishes them.</summary>
///<remarks>Publishing hands over what the tevent is made from into a bounded queue (<see cref="DroppingDispatchQueue{TItem}"/>), in<br/>
/// constant time, with no I/O and no await. That queue's pump makes the tevent, turning the exception into text and making the form<br/>
/// typed by the tessage, and hands it to the queue of each observer of it: a bounded queue of its own, so that a slow observer<br/>
/// fills only its own. A tevent dropped by either queue is told to the observers of<br/>
/// <see cref="IAdministrationTeventsMayHaveBeenMissed"/>.</remarks>
///<remarks>The endpoint joins inbox tries before stopping this dispatcher. It drains its queues while the container still<br/>
/// serves the observers their scopes (<see cref="StopAsync"/>).</remarks>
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
      _published = new DroppingDispatchQueue<Func<IAdministrationTevent>>("Administration tevent publishing", settings.TeventQueueCapacity, HandToItsObserversAsync,
                                                                          tellOfWhatWasDropped: readFromUtc =>
                                                                          {
                                                                             TellThatTeventsMayHaveBeenMissed(readFromUtc);
                                                                             return Task.CompletedTask;
                                                                          },
                                                                          backgroundExceptionReporter, taskRunner);
   }

   ///<summary>Publishes that a try of <paramref name="tessage"/> failed with <paramref name="failure"/>: <see cref="ITessageTryFailed"/>.</summary>
   internal void PublishTessageTryFailed(FailingTessage tessage, Exception failure) =>
      Publish(_clock.UtcNow.TruncateToMicroseconds(), () => TessageTryFailed.Of(_endpointId, tessage, failure));

   ///<summary>Publishes that <paramref name="tessage"/> was marked failed at <paramref name="markedFailedUtc"/>, its last try having<br/>
   /// failed with <paramref name="lastFailure"/>: <see cref="ITessageMarkedFailed"/>.</summary>
   internal void PublishTessageMarkedFailed(FailingTessage tessage, DateTime markedFailedUtc, Exception lastFailure) =>
      Publish(markedFailedUtc, () => TessageMarkedFailed.Of(_endpointId, tessage, markedFailedUtc, lastFailure));

   ///<summary>Publishes the terminal failure a retry policy has just decided from the recorded failure.</summary>
   internal void PublishTessageMarkedFailed(FailingTessage tessage, DateTime markedFailedUtc, HandlingFailure lastFailure) =>
      Publish(markedFailedUtc, () => TessageMarkedFailed.Of(_endpointId, tessage, markedFailedUtc, lastFailure));

   ///<summary>Whether anything observes the endpoint's administration tevents: when nothing does, nothing is worth reading to<br/>
   /// publish one.</summary>
   internal bool HasObservers => _observerQueues.Count > 0;

   ///<summary>Publishes again that <paramref name="tessage"/> was marked failed at <paramref name="markedFailedUtc"/>, its last try<br/>
   /// having failed with <paramref name="lastFailure"/>, as the record holds them: <see cref="ITessageMarkedFailed"/>. Waits for room<br/>
   /// in the publishing queue rather than drop it, so call it off every path that must not wait.</summary>
   internal async Task RepublishTessageMarkedFailedAsync(FailingTessage tessage, DateTime markedFailedUtc, HandlingFailure lastFailure, CancellationToken cancellationToken)
   {
      if(!HasObservers || _hasStopped) return;
      await _published.EnqueueWhenThereIsRoomAsync(() => TessageMarkedFailed.Of(_endpointId, tessage, markedFailedUtc, lastFailure), markedFailedUtc, cancellationToken).caf();
   }

   void Publish(DateTime readFromUtc, Func<IAdministrationTevent> makeTheTevent)
   {
      if(!HasObservers || _hasStopped) return;
      _published.TryEnqueue(makeTheTevent, readFromUtc);
   }

   Task HandToItsObserversAsync(Func<IAdministrationTevent> makeTheTevent, DateTime readFromUtc)
   {
      var tevent = makeTheTevent();
      var droppedForAnObserver = false;
      foreach(var observerQueue in _observerQueues.Where(it => it.Observes(tevent)))
         droppedForAnObserver |= !observerQueue.TryEnqueue(tevent, readFromUtc);

      if(droppedForAnObserver) TellThatTeventsMayHaveBeenMissed(readFromUtc);
      return Task.CompletedTask;
   }

   //An observer queue too full to take this either tells its own observer once it has room: see ObserverQueue.
   void TellThatTeventsMayHaveBeenMissed(DateTime readFromUtc)
   {
      var mayHaveBeenMissed = new AdministrationTeventsMayHaveBeenMissed(_endpointId, readFromUtc);
      foreach(var observerQueue in _observerQueues.Where(it => it.Observes(mayHaveBeenMissed)))
         observerQueue.TryEnqueue(mayHaveBeenMissed, readFromUtc);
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
