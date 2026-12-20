using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._private.Transport;
using Compze.Threading;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>For each publisher endpoint whose best-effort tevents this endpoint receives, its <em>delivering instance</em>: the one<br/>
/// instance of that publisher whose tevents and start notices this endpoint accepts. A <em>handover</em> is the delivering<br/>
/// instance changing to a newer instance of the publisher, as when the publisher restarts, or hands over to a new process.<br/>
/// Handover preserves publication order across instances: this endpoint handles one<br/>
/// tevent of a publisher at a time, and once it has let anything of a newer instance through, nothing of an older one.</summary>
///<remarks>During a handover, the instance being replaced is the <em>previous instance</em>, and this endpoint finishes with it<br/>
/// before the new one's tevents are handled and its start notices accepted: it handles the one tevent the previous<br/>
/// instance may still have in flight, or sees the previous instance's connection end, or gives up waiting after<br/>
/// <see cref="HandoverTimeout"/>. What the previous instance delivers after that is dropped, as best-effort allows.</remarks>
///<remarks>Which instance is newer is decided by when the instances were created (<see cref="EndpointInstance.StartedAfter"/>),<br/>
/// never by which of them reached this endpoint first. An older instance becomes the delivering instance again only once the<br/>
/// delivering instance's connection has ended and nothing of it is being handled, as when a new instance crashed while the old<br/>
/// one runs on: a handover of its own, whose start-notice handlers this endpoint requests itself, since the old instance sends<br/>
/// no new start notice. The design and its walk-through through the delivery guarantees are in<br/>
/// <c>src/Compze.Tessaging/dev_docs/WIP/best-effort-delivery-across-a-publishers-instances.md</c>.</remarks>
sealed class DeliveringPublisherInstances : IDisposable
{
   ///<summary>How long, at most, a handover waits for the previous instance's tevent in flight, while that instance stays<br/>
   /// connected and delivers nothing: about the time the TCP transport takes to notice a vanished machine<br/>
   /// (<see cref="VanishedMachineDetection"/>). A handover cannot distinguish an idle instance from one whose tevent is<br/>
   /// still on its way, so such a handover always waits this long.</summary>
   internal static readonly TimeSpan HandoverTimeout = TimeSpan.FromSeconds(10);

   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<DeliveringPublisherInstances>()
                                  .CreatedBy((SubscriptionNotificationHandlers handlers, TimeProvider clock) => new DeliveringPublisherInstances(handlers, clock)));

   readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
   readonly Dictionary<EndpointId, Publisher> _publishers = [];
   readonly SubscriptionNotificationHandlers _handlers;
   readonly TimeProvider _clock;
   readonly CancellationTokenSource _stopping = new();

   DeliveringPublisherInstances(SubscriptionNotificationHandlers handlers, TimeProvider clock)
   {
      _handlers = handlers;
      _clock = clock;
   }

   ///<summary>Handles a best-effort tevent that <paramref name="publisher"/> published, received over the connections whose<br/>
   /// presence is <paramref name="sender"/>, with <paramref name="handle"/> once its turn comes. Drops it instead when<br/>
   /// it came from an older instance than the delivering one, or the previous instance already had its tevent, or<br/>
   /// this endpoint stopped while the tevent waited.</summary>
   internal async Task HandleInPublisherOrderAsync(EndpointInstance publisher, IClientInstancePresence sender, Func<Task> handle)
   {
      var publisherState = _monitor.Update(() =>
      {
         var it = GetOrCreatePublisher(publisher.Endpoint);
         it.OnInstanceActivity(publisher, sender);
         return it;
      });
      bool handling;
      try { handling = await _monitor.UpdateWhenAsync(() => publisherState.CanDecideTeventHandling(publisher), () => publisherState.TryStartHandlingTevent(publisher), _stopping.Token).caf(); }
      catch(OperationCanceledException) when(_stopping.IsCancellationRequested) { return; }
      if(!handling) return;
      try { await handle().caf(); }
      finally { _monitor.Update(publisherState.OnTeventHandled); }
   }

   ///<summary>Accepts <paramref name="notice"/>, received over the connections whose presence is <paramref name="sender"/>: a start<br/>
   /// notice of the delivering instance requests the publisher's start-notice handlers once this endpoint has finished with any<br/>
   /// previous instance, and one of an older instance is acknowledged and ignored. Not accepted when the notice is for another<br/>
   /// instance of this endpoint, names a publisher no handler is registered for, or this endpoint is stopping.</summary>
   ///<remarks>The acknowledgement immediately confirms receipt, even if the handlers must wait.</remarks>
   internal SubscriptionAcknowledgement Accept(DeliveryStartedOrResumedNotice notice, IClientInstancePresence sender)
   {
      if(!_handlers.CanAccept(notice) || _stopping.IsCancellationRequested) return new SubscriptionAcknowledgement(false);
      var publisher = new EndpointInstance(notice.Publisher, notice.PublisherInstance);
      _monitor.Update(() => GetOrCreatePublisher(notice.Publisher).OnNoticeReceived(publisher, sender, () => _handlers.Accept(notice)));
      return new SubscriptionAcknowledgement(true);
   }

   ///<summary>Ends every wait: a tevent waiting for its turn is dropped, and a start notice waiting for a handover to finish never<br/>
   /// requests its handlers. Called as the endpoint stops, before it waits for what it is executing for its peers.</summary>
   internal void Stop()
   {
      _stopping.Cancel();
      _monitor.Update(() =>
      {
         foreach(var publisher in _publishers.Values) publisher.Stop();
      });
   }

   public void Dispose() => _stopping.Dispose();

   Publisher GetOrCreatePublisher(EndpointId endpoint)
   {
      if(!_publishers.TryGetValue(endpoint, out var publisher)) _publishers.Add(endpoint, publisher = new Publisher(endpoint, this));
      return publisher;
   }

   ///<summary>What this endpoint knows of one publisher endpoint's instances: its delivering instance, and during a handover, the<br/>
   /// previous instance. Every member is called under the monitor of the <see cref="DeliveringPublisherInstances"/> it belongs to.</summary>
   sealed class Publisher(EndpointId endpoint, DeliveringPublisherInstances owner)
   {
      readonly EndpointId _endpoint = endpoint;
      readonly DeliveringPublisherInstances _owner = owner;
      Instance? _delivering;
      Instance? _previous;
      bool _isHandlingTevent;

      ///<summary>Records a tevent or notice from <paramref name="instance"/> over <paramref name="sender"/>.<br/>
      /// A newer instance starts a handover. An older instance can resume delivery after the current one disconnects.</summary>
      internal void OnInstanceActivity(EndpointInstance instance, IClientInstancePresence sender)
      {
         if(_delivering == null) _delivering = new Instance(instance, sender, requestStartHandlersOnHandover: false);
         else if(_delivering.Is(instance)) _delivering.Sender = sender;
         else if(_previous?.Is(instance) == true) UpdatePreviousInstanceConnection(sender);
         else if(instance.StartedAfter(_delivering.Identity)) HandOverTo(new Instance(instance, sender, requestStartHandlersOnHandover: false));
         else if(IsDeliveringInstanceDisconnectedAndIdle)
         {
            _owner.Log().Info($"{_delivering.Identity} delivers no more: its connection has ended. Best-effort tevents of the earlier {instance} are handled again, from now on.");
            HandOverTo(new Instance(instance, sender, requestStartHandlersOnHandover: true));
         }
      }

      ///<summary>Whether a tevent of <paramref name="instance"/> can now be handled or dropped: one of the delivering instance waits<br/>
      /// for the handover to finish and for the tevent before it; one of the previous instance, for the tevent it was handling.</summary>
      internal bool CanDecideTeventHandling(EndpointInstance instance)
      {
         if(_delivering?.Is(instance) == true) return _previous == null && !_isHandlingTevent;
         if(_previous?.Is(instance) == true) return _previous.HasAcceptedFinalTevent || !_isHandlingTevent;
         return true;
      }

      ///<summary>Starts handling a tevent from the delivering instance or the previous instance's final tevent.<br/>
      /// Call only after <see cref="CanDecideTeventHandling"/> returns true.</summary>
      internal bool TryStartHandlingTevent(EndpointInstance instance)
      {
         if(_delivering?.Is(instance) == true)
         {
            _isHandlingTevent = true;
            return true;
         }
         if(_previous?.Is(instance) != true || _previous.HasAcceptedFinalTevent)
         {
            _owner.Log().Info($"Dropped a best-effort tevent of {instance}: it delivers no more, since {_delivering!.Identity} is delivering.");
            return false;
         }
         _previous.HasAcceptedFinalTevent = true;
         _isHandlingTevent = true;
         return true;
      }

      internal void OnTeventHandled()
      {
         _isHandlingTevent = false;
         CompleteHandoverIfReady();
      }

      ///<summary>A start notice of <paramref name="instance"/> arrived over <paramref name="sender"/>: <paramref name="accept"/> runs when<br/>
      /// the notice is the delivering instance's and no handover is under way, or else when the handover finishes. A notice of an<br/>
      /// older instance is ignored.</summary>
      internal void OnNoticeReceived(EndpointInstance instance, IClientInstancePresence sender, Action accept)
      {
         OnInstanceActivity(instance, sender);
         if(_delivering?.Is(instance) != true) return;
         if(_previous == null) accept();
         else _delivering.DeferNoticeAcceptance(accept);
      }

      internal void Stop() => _previous?.StopHandoverTimer();

      bool IsDeliveringInstanceDisconnectedAndIdle => _delivering!.Sender.Ended.IsCompleted && !(_previous == null && _isHandlingTevent);

      ///<summary>Starts a handover to <paramref name="next"/>. When one is already under way, its previous instance stays the<br/>
      /// previous instance, and the instance it was handing over to, which never got to deliver, is replaced by <paramref name="next"/>.</summary>
      void HandOverTo(Instance next)
      {
         if(_previous == null)
         {
            var previous = _previous = _delivering!;
            previous.HasAcceptedFinalTevent = _isHandlingTevent;
            previous.StartHandoverTimer(_owner._clock, () => _owner._monitor.Update(() =>
            {
               if(_previous != previous || _owner._stopping.IsCancellationRequested) return;
               previous.HasHandoverTimedOut = true;
               CompleteHandoverIfReady();
            }));
            MonitorPreviousInstanceDisconnect();
         }
         _delivering = next;
         CompleteHandoverIfReady();
      }

      void UpdatePreviousInstanceConnection(IClientInstancePresence sender)
      {
         _previous!.Sender = sender;
         MonitorPreviousInstanceDisconnect();
      }

      void MonitorPreviousInstanceDisconnect() =>
         _ = _previous!.Sender.Ended.ContinueWith(_ => _owner._monitor.Update(CompleteHandoverIfReady), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

      ///<summary>Finishes the handover once this endpoint is done with the previous instance: nothing of it is being handled, and<br/>
      /// it has accepted its final tevent, its connection has ended or the handover timeout has expired.</summary>
      void CompleteHandoverIfReady()
      {
         if(_previous == null || _isHandlingTevent) return;
         if(!(_previous.HasAcceptedFinalTevent || _previous.Sender.Ended.IsCompleted || _previous.HasHandoverTimedOut)) return;
         if(_previous.HasHandoverTimedOut && !_previous.HasAcceptedFinalTevent && !_previous.Sender.Ended.IsCompleted)
            _owner.Log().Warning($"Best-effort delivery passed from {_previous.Identity} to {_delivering!.Identity} after waiting {HandoverTimeout} for the earlier instance's last tevent, which may be lost: it stayed connected and delivered nothing.");
         _previous.StopHandoverTimer();
         _previous = null;
         _delivering!.StartDelivery(_owner._handlers, _endpoint);
      }
   }

   ///<summary>One instance of a publisher, as this endpoint knows it.</summary>
   sealed class Instance(EndpointInstance identity, IClientInstancePresence sender, bool requestStartHandlersOnHandover)
   {
      readonly List<Action> _pendingNoticeAcceptances = [];
      readonly bool _requestStartHandlersOnHandover = requestStartHandlersOnHandover;
      ITimer? _handoverTimer;

      internal EndpointInstance Identity { get; } = identity;

      ///<summary>The presence of the client instance the instance's latest tevent or notice came from.</summary>
      internal IClientInstancePresence Sender { get; set; } = sender;

      ///<summary>Whether the previous instance's final tevent is being handled or has already been handled.</summary>
      internal bool HasAcceptedFinalTevent { get; set; }

      ///<summary>As the previous instance: whether the handover has waited <see cref="DeliveringPublisherInstances.HandoverTimeout"/> for it.</summary>
      internal bool HasHandoverTimedOut { get; set; }

      internal bool Is(EndpointInstance instance) => Identity == instance;

      internal void DeferNoticeAcceptance(Action accept) => _pendingNoticeAcceptances.Add(accept);

      internal void StartHandoverTimer(TimeProvider clock, Action onTimeout) =>
         _handoverTimer = clock.CreateTimer(_ => onTimeout(), null, HandoverTimeout, Timeout.InfiniteTimeSpan);
      internal void StopHandoverTimer() => _handoverTimer?.Dispose();

      ///<summary>A handover to this instance finished: it accepts the start notices that waited for that, and, when it took the place<br/>
      /// of a newer instance that is gone, requests the start-notice handlers of <paramref name="publisher"/> itself.</summary>
      internal void StartDelivery(SubscriptionNotificationHandlers handlers, EndpointId publisher)
      {
         if(_requestStartHandlersOnHandover) handlers.RequestHandlersFor(publisher);
         _pendingNoticeAcceptances.ForEach(accept => accept());
         _pendingNoticeAcceptances.Clear();
      }
   }
}
