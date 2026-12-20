using System.Transactions;
using Compze.Internals.TransactionsBX;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging._private.Transport;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

static class BestEffortTeventDeliveryRegistrar
{
   ///<summary><paramref name="requiredPeers"/> and <paramref name="peersWithOfflineQueueingDisabled"/> are captured by reference and read when<br/>
   /// the container builds — after the composition's <c>RequirePeers</c>/<c>DoNotQueueTeventsFor</c> declarations, which the<br/>
   /// distributed Tessaging feature collects into them.</summary>
   public static IComponentRegistrar BestEffortTeventDelivery(this IComponentRegistrar registrar, IReadOnlyList<EndpointId> requiredPeers, IReadOnlyList<EndpointId> peersWithOfflineQueueingDisabled, BestEffortSubscriptionDeclarations subscriptions)
      => registrar.Register(Singleton.For<SubscriptionNotificationRetry>().CreatedBy((TimeProvider clock) => new SubscriptionNotificationRetry(clock)))
                  .Register(Singleton.For<SubscriptionNotificationHandlers>()
                                     .CreatedBy((IScopeFactory scopes, EndpointInstance instance, SubscriptionNotificationRetry retry)
                                                   => subscriptions.Build(scopes, instance, retry)))
                  .Register(Singleton.For<BestEffortAttachments>()
                                     .CreatedBy((EndpointInstance instance, SubscriptionNotificationHandlers handlers, ITypeMap map, SubscriptionNotificationRetry retry)
                                                   => new BestEffortAttachments(instance, handlers, map, retry)))
                  .Register(Singleton.For<BestEffortTeventQueues>()
                                     .CreatedBy((ITypeMap typeMap, ITessagesInFlightTracker tessagesInFlightTracker) => new BestEffortTeventQueues(requiredPeers, peersWithOfflineQueueingDisabled, typeMap, tessagesInFlightTracker)))
                  //The stream factory grants the router's connections their best-effort delivery streams, each draining its peer's queue - the same wiring idiom as the exactly-once stream factory the outbox registers.
                  .Register(Singleton.For<TessagingConnection.BestEffortDeliveryStream.Factory>()
                                     .CreatedBy((BestEffortTeventQueues queues, BestEffortAttachments attachments) => new TessagingConnection.BestEffortDeliveryStream.Factory(queues, attachments)))
                  .Register(BestEffortTeventDeliveryLeg.RegisterWith);
}

///<summary>Queues best-effort tevents for known subscribers, including disconnected peers. Each <see cref="UnitOfWorkBatch"/><br/>
/// enqueues during prepare. A live connection drains its <see cref="BestEffortTeventQueues.PeerQueue"/> in commit order<br/>
/// once the unit of work commits. See <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c>.</summary>
partial class BestEffortTeventDeliveryLeg : IBestEffortTeventDeliveryLeg
{
   internal static void RegisterWith(IComponentRegistrar registrar)
      //Wiring the leg into the delivery-leg set is what makes the endpoint's IUnitOfWorkTeventPublisher route best-effort tevents across the wire.
      => registrar.Register(Singleton.ForSet<IBestEffortTeventDeliveryLeg>()
                                     .CreatedBy((IPeerRegistry peerRegistry, BestEffortTeventQueues queues, ITessagesInFlightTracker tessagesInFlightTracker, ITypeMap typeMap, TessagingSerializer serializer, BestEffortAttachments attachments)
                                                   => new BestEffortTeventDeliveryLeg(peerRegistry, queues, tessagesInFlightTracker, typeMap, serializer, attachments)));

   readonly BestEffortAttachments _attachments;
   readonly IPeerRegistry _peerRegistry;
   readonly BestEffortTeventQueues _queues;
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITypeMap _typeMap;
   readonly TessagingSerializer _serializer;

   ///<summary>What each unit of work that has yet to complete publishes, by its transaction's local identifier.</summary>
   readonly IThreadShared<Dictionary<string, UnitOfWorkBatch>> _batchesByTransactionId = IThreadShared.New(new Dictionary<string, UnitOfWorkBatch>());

   BestEffortTeventDeliveryLeg(IPeerRegistry peerRegistry, BestEffortTeventQueues queues, ITessagesInFlightTracker tessagesInFlightTracker, ITypeMap typeMap, TessagingSerializer serializer, BestEffortAttachments attachments)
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
      //Known subscribers include disconnected peers. Local participation handlers run in process.
      //Until discovery, required peers receive all publications because their subscriptions are unknown.
      //Read the queues before the registry. Discovery records the advertisement before filtering held tevents.
      //Reading in reverse order could miss a peer in both collections during that transition.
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
            var queue = _queues.GetOrCreateQueue(subscriberId);
            if(queue.TryReserveSlot()) reservations.Add(queue);
         }
         if(reservations.Count == 0)
         {
            RegisterSubscriberCheckForUnreservedPublication(transaction, attachmentNumber, wrapperType);
            return;
         }

         var envelope = SerializeForDelivery(wrappedTevent);
         this.Log().Debug($"Publishing best-effort tevent {envelope.TessageId} ({wrappedTevent.GetType().Name}) to {reservations.Count} subscriber peer(s)");
         AddToUnitOfWorkBatch(transaction, new Publication(envelope, reservations, attachmentNumber, wrapperType));
      }
      catch
      {
         ReleaseReservations();
         throw;
      }

      void ReleaseReservations() => reservations.ForEach(it => it.ReleaseReservation());
   }

   //Without reservations the commit callback only needs the attachment number and type. The payload can be collected.
   void RegisterSubscriberCheckForUnreservedPublication(Transaction transaction, long attachmentNumber, Type wrapperType) =>
      transaction.OnCommittedSuccessfully(() => _attachments.CheckNewSubscribersOnCommit(attachmentNumber, wrapperType));

   TransportTessage.OutGoing SerializeForDelivery(IPublisherTevent<IRemotableTevent> wrappedTevent) =>
      TransportTessage.OutGoing.Create(wrappedTevent, TessageId.New(), _typeMap, _serializer);

   ///<summary>Appends <paramref name="publication"/> to the batch for <paramref name="transaction"/>.</summary>
   void AddToUnitOfWorkBatch(Transaction transaction, Publication publication)
   {
      var newBatch = _batchesByTransactionId.Locked(UnitOfWorkBatch? (batches) =>
      {
         var transactionId = transaction.TransactionInformation.LocalIdentifier;
         if(batches.TryGetValue(transactionId, out var batch))
         {
            batch.Add(publication);
            return null;
         }

         batches.Add(transactionId, batch = new UnitOfWorkBatch(this, transactionId, publication));
         return batch;
      });

      newBatch?.EnlistInUnitOfWork();
   }
}
