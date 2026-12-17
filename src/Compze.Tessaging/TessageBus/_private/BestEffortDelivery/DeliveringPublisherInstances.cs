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
/// It is what keeps a publisher's tevents in the order they were published across its instances: this endpoint handles one<br/>
/// tevent of a publisher at a time, and once it has let anything of a newer instance through, nothing of an older one.</summary>
///<remarks>During a handover, the instance being replaced is the <em>previous instance</em>, and this endpoint finishes with it<br/>
/// before the new one's tevents are handled and its start notices accepted: it handles the one tevent the previous<br/>
/// instance may still have in flight, or sees the previous instance's connection end, or gives up waiting after<br/>
/// <see cref="HandoverLimit"/>. What the previous instance delivers after that is dropped, as best-effort allows.</remarks>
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
   /// (<see cref="VanishedMachineDetection"/>). A handover can't tell an instance with nothing in flight from one whose tevent is<br/>
   /// still on its way, so such a handover always waits this long.</summary>
   internal static readonly TimeSpan HandoverLimit = TimeSpan.FromSeconds(10);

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
   /// presence is <paramref name="sender"/>, with <paramref name="handle"/> once its turn comes. False when it is dropped instead,<br/>
   /// unhandled: it came from an older instance than the delivering one, or the previous instance already had its tevent, or<br/>
   /// this endpoint stopped while the tevent waited.</summary>
   internal async Task<bool> HandleInTurnAsync(EndpointInstance publisher, IClientInstancePresence sender, Func<Task> handle)
   {
      var itsPublisher = _monitor.Update(() =>
      {
         var it = PublisherCalled(publisher.Endpoint);
         it.Arrived(publisher, sender);
         return it;
      });
      bool handling;
      try { handling = await _monitor.UpdateWhenAsync(() => itsPublisher.CanDecideOnATeventOf(publisher), () => itsPublisher.TakesATeventOf(publisher), _stopping.Token).caf(); }
      catch(OperationCanceledException) when(_stopping.IsCancellationRequested) { return false; }
      if(!handling) return false;
      try { await handle().caf(); }
      finally { _monitor.Update(itsPublisher.HandledATevent); }
      return true;
   }

   ///<summary>Accepts <paramref name="notice"/>, received over the connections whose presence is <paramref name="sender"/>: a start<br/>
   /// notice of the delivering instance requests the publisher's start-notice handlers once this endpoint has finished with any<br/>
   /// previous instance, and one of an older instance is acknowledged and ignored. Not accepted when the notice is for another<br/>
   /// instance of this endpoint, names a publisher no handler is registered for, or this endpoint is stopping.</summary>
   ///<remarks>The acknowledgement is answered at once, whatever waits: it tells the publisher that the notice arrived.</remarks>
   internal SubscriptionAcknowledgement Accept(DeliveryStartedOrResumedNotice notice, IClientInstancePresence sender)
   {
      if(!_handlers.CanAccept(notice) || _stopping.IsCancellationRequested) return new SubscriptionAcknowledgement(false);
      var publisher = new EndpointInstance(notice.Publisher, notice.PublisherInstance);
      _monitor.Update(() => PublisherCalled(notice.Publisher).NoticeArrived(publisher, sender, () => _handlers.Accept(notice)));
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

   Publisher PublisherCalled(EndpointId endpoint)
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
      bool _handlingATevent;

      ///<summary>Takes note of something of <paramref name="instance"/> arriving over <paramref name="sender"/>: a newer instance<br/>
      /// than the delivering one starts a handover to it, and an older one takes the delivering instance's place when the<br/>
      /// delivering instance is gone.</summary>
      internal void Arrived(EndpointInstance instance, IClientInstancePresence sender)
      {
         if(_delivering == null) _delivering = new Instance(instance, sender, requestsItsStartNoticeHandlersItself: false);
         else if(_delivering.Is(instance)) _delivering.Sender = sender;
         else if(_previous?.Is(instance) == true) FollowThePreviousInstanceTo(sender);
         else if(instance.StartedAfter(_delivering.Identity)) HandOverTo(new Instance(instance, sender, requestsItsStartNoticeHandlersItself: false));
         else if(TheDeliveringInstanceIsGone)
         {
            _owner.Log().Info($"{_delivering.Identity} delivers no more: its connection has ended. Best-effort tevents of the earlier {instance} are handled again, from now on.");
            HandOverTo(new Instance(instance, sender, requestsItsStartNoticeHandlersItself: true));
         }
      }

      ///<summary>Whether a tevent of <paramref name="instance"/> can now be handled or dropped: one of the delivering instance waits<br/>
      /// for the handover to finish and for the tevent before it; one of the previous instance, for the tevent it was handling.</summary>
      internal bool CanDecideOnATeventOf(EndpointInstance instance)
      {
         if(_delivering?.Is(instance) == true) return _previous == null && !_handlingATevent;
         if(_previous?.Is(instance) == true) return _previous.HadItsTeventDuringTheHandover || !_handlingATevent;
         return true;
      }

      ///<summary>Whether a tevent of <paramref name="instance"/> is to be handled, rather than dropped, now that it<br/>
      /// <see cref="CanDecideOnATeventOf"/>: the delivering instance's are, and so is the previous instance's one tevent.</summary>
      internal bool TakesATeventOf(EndpointInstance instance)
      {
         if(_delivering?.Is(instance) == true)
         {
            _handlingATevent = true;
            return true;
         }
         if(_previous?.Is(instance) != true || _previous.HadItsTeventDuringTheHandover)
         {
            _owner.Log().Info($"Dropped a best-effort tevent of {instance}: it delivers no more, since {_delivering!.Identity} is delivering.");
            return false;
         }
         _previous.HadItsTeventDuringTheHandover = true;
         _handlingATevent = true;
         return true;
      }

      internal void HandledATevent()
      {
         _handlingATevent = false;
         FinishTheHandoverIfItIsDue();
      }

      ///<summary>A start notice of <paramref name="instance"/> arrived over <paramref name="sender"/>: <paramref name="accept"/> runs when<br/>
      /// the notice is the delivering instance's and no handover is under way, or else when the handover finishes. A notice of an<br/>
      /// older instance is ignored.</summary>
      internal void NoticeArrived(EndpointInstance instance, IClientInstancePresence sender, Action accept)
      {
         Arrived(instance, sender);
         if(_delivering?.Is(instance) != true) return;
         if(_previous == null) accept();
         else _delivering.AcceptWhenItDelivers(accept);
      }

      internal void Stop() => _previous?.StopWaitingForTheHandoverLimit();

      bool TheDeliveringInstanceIsGone => _delivering!.Sender.Ended.IsCompleted && !(_previous == null && _handlingATevent);

      ///<summary>Starts a handover to <paramref name="next"/>. When one is already under way, its previous instance stays the<br/>
      /// previous instance, and the instance it was handing over to, which never got to deliver, is replaced by <paramref name="next"/>.</summary>
      void HandOverTo(Instance next)
      {
         if(_previous == null)
         {
            var previous = _previous = _delivering!;
            previous.HadItsTeventDuringTheHandover = _handlingATevent;
            previous.StartWaitingForTheHandoverLimit(_owner._clock, () => _owner._monitor.Update(() =>
            {
               if(_previous != previous || _owner._stopping.IsCancellationRequested) return;
               previous.TheHandoverLimitPassed = true;
               FinishTheHandoverIfItIsDue();
            }));
            WatchForTheEndOfThePreviousInstancesConnection();
         }
         _delivering = next;
         FinishTheHandoverIfItIsDue();
      }

      void FollowThePreviousInstanceTo(IClientInstancePresence sender)
      {
         _previous!.Sender = sender;
         WatchForTheEndOfThePreviousInstancesConnection();
      }

      void WatchForTheEndOfThePreviousInstancesConnection() =>
         _ = _previous!.Sender.Ended.ContinueWith(_ => _owner._monitor.Update(FinishTheHandoverIfItIsDue), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

      ///<summary>Finishes the handover once this endpoint is done with the previous instance: nothing of it is being handled, and<br/>
      /// it had its one tevent, or its connection has ended, or the handover limit has passed.</summary>
      void FinishTheHandoverIfItIsDue()
      {
         if(_previous == null || _handlingATevent) return;
         if(!(_previous.HadItsTeventDuringTheHandover || _previous.Sender.Ended.IsCompleted || _previous.TheHandoverLimitPassed)) return;
         if(_previous.TheHandoverLimitPassed && !_previous.HadItsTeventDuringTheHandover && !_previous.Sender.Ended.IsCompleted)
            _owner.Log().Warning($"Best-effort delivery passed from {_previous.Identity} to {_delivering!.Identity} after waiting {HandoverLimit} for the earlier instance's last tevent, which may be lost: it stayed connected and delivered nothing.");
         _previous.StopWaitingForTheHandoverLimit();
         _previous = null;
         _delivering!.StartsDelivering(_owner._handlers, _endpoint);
      }
   }

   ///<summary>One instance of a publisher, as this endpoint knows it.</summary>
   sealed class Instance(EndpointInstance identity, IClientInstancePresence sender, bool requestsItsStartNoticeHandlersItself)
   {
      readonly List<Action> _acceptWhenItDelivers = [];
      readonly bool _requestsItsStartNoticeHandlersItself = requestsItsStartNoticeHandlersItself;
      ITimer? _handoverLimit;

      internal EndpointInstance Identity { get; } = identity;

      ///<summary>The presence of the client instance the instance's latest tevent or notice came from.</summary>
      internal IClientInstancePresence Sender { get; set; } = sender;

      ///<summary>As the previous instance: whether it has had its one tevent since the handover started, handled or being handled.</summary>
      internal bool HadItsTeventDuringTheHandover { get; set; }

      ///<summary>As the previous instance: whether the handover has waited <see cref="HandoverLimit"/> for it.</summary>
      internal bool TheHandoverLimitPassed { get; set; }

      internal bool Is(EndpointInstance instance) => Identity == instance;

      internal void AcceptWhenItDelivers(Action accept) => _acceptWhenItDelivers.Add(accept);

      internal void StartWaitingForTheHandoverLimit(TimeProvider clock, Action limitPassed) =>
         _handoverLimit = clock.CreateTimer(_ => limitPassed(), null, HandoverLimit, Timeout.InfiniteTimeSpan);
      internal void StopWaitingForTheHandoverLimit() => _handoverLimit?.Dispose();

      ///<summary>A handover to this instance finished: it accepts the start notices that waited for that, and, when it took the place<br/>
      /// of a newer instance that is gone, requests the start-notice handlers of <paramref name="publisher"/> itself.</summary>
      internal void StartsDelivering(SubscriptionNotificationHandlers handlers, EndpointId publisher)
      {
         if(_requestsItsStartNoticeHandlersItself) handlers.RequestFor(publisher);
         _acceptWhenItDelivers.ForEach(accept => accept());
         _acceptWhenItDelivers.Clear();
      }
   }
}
