using System.Text;
using System.Transactions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

static class BestEffortTeventDeliveryRegistrar
{
   ///<summary><paramref name="requiredPeers"/> and <paramref name="peersNotQueuedFor"/> are captured by reference and read when<br/>
   /// the container builds — after the composition's <c>RequirePeers</c>/<c>DoNotQueueTeventsFor</c> declarations, which the<br/>
   /// distributed Tessaging feature collects into them.</summary>
   public static IComponentRegistrar BestEffortTeventDelivery(this IComponentRegistrar registrar, IReadOnlyList<EndpointId> requiredPeers, IReadOnlyList<EndpointId> peersNotQueuedFor, BestEffortSubscriptionDeclarations subscriptions)
      => registrar.Register(Singleton.For<SubscriptionNotificationHandlers>().CreatedBy((IScopeFactory scopes) => subscriptions.Build(scopes)))
                  .Register(Singleton.For<BestEffortAttachments>().CreatedBy((EndpointConfiguration endpoint, SubscriptionNotificationHandlers handlers, ITypeMap map) => new BestEffortAttachments(endpoint, handlers, map)))
                  .Register(Singleton.For<BestEffortTeventQueues>()
                                     .CreatedBy((ITypeMap typeMap, ITessagesInFlightTracker tessagesInFlightTracker) => new BestEffortTeventQueues(requiredPeers, peersNotQueuedFor, typeMap, tessagesInFlightTracker)))
                  //The stream factory grants the router's connections their best-effort delivery streams, each draining its peer's queue - the same wiring idiom as the exactly-once stream factory the outbox registers.
                  .Register(Singleton.For<TessagingConnection.BestEffortDeliveryStream.Factory>()
                                     .CreatedBy((BestEffortTeventQueues queues, BestEffortAttachments attachments) => new TessagingConnection.BestEffortDeliveryStream.Factory(queues, attachments)))
                  .Register(BestEffortTeventDeliveryLeg.RegisterWith);
}

///<summary>The <see cref="IBestEffortTeventDeliveryLeg"/>: fans a published best-effort tevent out to the peer registry's<br/>
/// remembered subscribers — never to whoever happens to be connected — by enqueueing it, on commit, into each subscriber's<br/>
/// in-memory queue (<see cref="BestEffortTeventQueues"/>). A live subscriber's connection drains its queue immediately; a<br/>
/// subscriber that is down accumulates its tessages in order and receives them on its return<br/>
/// (see <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c> and <c>src/Compze.Tessaging/dev_docs/peers.md</c>).</summary>
class BestEffortTeventDeliveryLeg : IBestEffortTeventDeliveryLeg
{
   internal static void RegisterWith(IComponentRegistrar registrar)
      //Wiring the leg into the delivery-leg set is what makes the endpoint's IUnitOfWorkTeventPublisher route best-effort tevents across the wire.
      => registrar.Register(Singleton.ForSet<IBestEffortTeventDeliveryLeg>()
                                     .CreatedBy((IPeerRegistry peerRegistry, BestEffortTeventQueues queues, ITessagesInFlightTracker tessagesInFlightTracker, ITypeMap typeMap, ITessagingSerializer serializer, BestEffortAttachments attachments)
                                                   => new BestEffortTeventDeliveryLeg(peerRegistry, queues, tessagesInFlightTracker, typeMap, serializer, attachments)));

   readonly BestEffortAttachments _attachments;
   readonly IPeerRegistry _peerRegistry;
   readonly BestEffortTeventQueues _queues;
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITypeMap _typeMap;
   readonly ITessagingSerializer _serializer;

   BestEffortTeventDeliveryLeg(IPeerRegistry peerRegistry, BestEffortTeventQueues queues, ITessagesInFlightTracker tessagesInFlightTracker, ITypeMap typeMap, ITessagingSerializer serializer, BestEffortAttachments attachments)
   {
      _attachments = attachments;
      _peerRegistry = peerRegistry;
      _queues = queues;
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _typeMap = typeMap;
      _serializer = serializer;
   }

   public void PublishBestEffort(IPublisherTevent<IRemotableTevent> wrappedTevent)
   {
      //Fan-out membership is the peer registry's remembered subscribers, never the live connections: a subscribing peer that is
      //down at publish time still gets the tevent queued, and its next connection's stream drains the queue on its return.
      //(A peer is another endpoint, so the registry never lists us: tevents to ourselves dispatch synchronously in-process.)
      //A required peer not yet met additionally gets everything - its subscriptions are unknown until its first advertisement,
      //which resolves what was held for it. Read from the queues BEFORE the registry, deliberately: first contact records the
      //advertisement in the registry before the held tevents flush, so this read order can never miss a peer mid-transition -
      //the reverse order could see it in neither.
      var attachmentNumber = _attachments.Number;
      var wrapperType = wrappedTevent.GetType();
      var peersAwaitingFirstContact = _queues.PeersAwaitingFirstContact;
      var subscriberIds = peersAwaitingFirstContact.Count == 0
                             ? _peerRegistry.SubscriberIdsFor(wrappedTevent)
                             : [..peersAwaitingFirstContact.Union(_peerRegistry.SubscriberIdsFor(wrappedTevent))];
      var transaction = Transaction.Current._assert().NotNull();
      var reservations = new List<BestEffortTeventQueues.PeerQueue>(subscriberIds.Count);
      try
      {
         foreach(var subscriberId in subscriberIds)
         {
            var queue = _queues.For(subscriberId);
            if(queue.TryReserveSlot()) reservations.Add(queue);
         }
         if(reservations.Count == 0)
         {
            CheckOnCommitWithoutTakers(transaction, attachmentNumber, wrapperType);
            return;
         }

         var envelope = SerializeForDelivery(wrappedTevent);
         this.Log().Debug($"Publishing best-effort tevent {envelope.TessageId} ({wrappedTevent.GetType().Name}) to {reservations.Count} subscriber peer(s)");
         transaction.TransactionCompleted += (_, completion) =>
         {
            if(completion.Transaction._assert().NotNull().TransactionInformation.Status == TransactionStatus.Committed)
            {
               EnqueueOnCommit(envelope, reservations);
               _attachments.CheckNewSubscribersOnCommit(attachmentNumber, wrapperType);
            }
            else
               ReleaseReservations();
         };
      }
      catch
      {
         ReleaseReservations();
         throw;
      }

      void ReleaseReservations() => reservations.ForEach(it => it.ReleaseReservation());
   }

   // Capture only the subscription type and number when nobody took the tevent. The payload can be collected before commit.
   void CheckOnCommitWithoutTakers(Transaction transaction, long attachmentNumber, Type wrapperType) =>
      transaction.OnCommittedSuccessfully(() => _attachments.CheckNewSubscribersOnCommit(attachmentNumber, wrapperType));

   TransportTessage.OutGoing SerializeForDelivery(IPublisherTevent<IRemotableTevent> wrappedTevent)
   {
      var envelopeId = TessageId.New();
      try { return TransportTessage.OutGoing.Create(wrappedTevent, envelopeId, _typeMap, _serializer); }
      catch(EncoderFallbackException cause)
      {
         var failure = new InvalidDataException($"Cannot publish best-effort tevent {envelopeId} ({wrappedTevent.Tevent.GetType().FullName}) because its wire representation cannot be encoded as UTF-8.", cause);
         Transaction.Current?.Rollback(failure);
         throw failure;
      }
   }

   void EnqueueOnCommit(TransportTessage.OutGoing envelope, List<BestEffortTeventQueues.PeerQueue> reservations)
   {
      foreach(var queue in reservations)
      {
         _tessagesInFlightTracker.QueuedForBestEffortDelivery(envelope, queue.PeerId);
         if(!queue.Enqueue(envelope))
            _tessagesInFlightTracker.DroppedBeforeDelivery(envelope, queue.PeerId);
      }
   }
}
