using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Peers._private;

using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus._private.Outbox;

static class OutboxRegistrar
{
   public static IComponentRegistrar Outbox(this IComponentRegistrar registrar)
      => registrar.Register(_private.Outbox.Outbox.RegisterWith);
}

#pragma warning disable CA1724 // Type name intentionally matches namespace concept
partial class Outbox : IOutbox
{
   internal static void RegisterWith(IComponentRegistrar registrar)
   {
      registrar.Register(Singleton.For<IOutbox>()
                                  .CreatedBy((ITessagingRouter tessagingRouter, ITessageStorage tessageStorage, IPeerRegistry peerRegistry, IHandlerAvailability handlerAvailability)
                                                => new Outbox(tessagingRouter, tessageStorage, peerRegistry, handlerAvailability)));
      //Wiring the outbox is what wires the endpoint's exactly-once tevent delivery: the outbox joins the delivery-leg set the IUnitOfWorkTeventPublisher routes through...
      registrar.Register(Singleton.ForSet<IExactlyOnceTeventDeliveryLeg>().CreatedBy((IOutbox outbox) => outbox));
      //...and what grants the router's connections their exactly-once delivery streams, backed by the outbox's storage: on an endpoint without the outbox this set is empty and connections carry no such stream (see TessagingConnection).
      registrar.Register(Singleton.ForSet<TessagingConnection.ExactlyOnceDeliveryStream.Factory>().CreatedBy((ITessageStorage tessageStorage) => new TessagingConnection.ExactlyOnceDeliveryStream.Factory(tessageStorage)));
      //...and the outbox's side of the peer lifecycle: the peer registry notifies the observer set on every recorded advertisement, and this member keeps the undelivered rows consistent with what each peer's advertisement declares. An endpoint without the outbox contributes nothing.
      registrar.Register(Singleton.ForSet<IPeerLifecycleObserver>().CreatedBy((ITessageStorage tessageStorage, TeventTypeClosures teventTypeClosures) => new PeerLifecycleObserver(tessageStorage, teventTypeClosures)));
      registrar.Register(TessageStorage.RegisterWith);
   }

   readonly ITessageStorage _storage;
   readonly IPeerRegistry _peerRegistry;
   readonly ITessagingRouter _tessagingRouter;
   readonly IHandlerAvailability _handlerAvailability;

   Outbox(ITessagingRouter tessagingRouter, ITessageStorage tessageStorage, IPeerRegistry peerRegistry, IHandlerAvailability handlerAvailability)
   {
      _storage = tessageStorage;
      _peerRegistry = peerRegistry;
      _tessagingRouter = tessagingRouter;
      _handlerAvailability = handlerAvailability;
   }

   public void PublishTransactionally(IPublisherTevent<IExactlyOnceTevent> wrappedTevent)
   {
      var transaction = TheTransactionToPublishWithin(wrappedTevent);
      var subscriberIds = _peerRegistry.SubscriberIdsFor(wrappedTevent);
      var (saved, assignedSequenceNumbers) = _storage.SaveTessage(wrappedTevent, wrappedTevent.Tevent.Id, [..subscriberIds]);
      EnqueueAtTheCommitOf(transaction, wrappedTevent, subscriberIds, saved, assignedSequenceNumbers);
   }

   public async Task PublishTransactionallyAsync(IPublisherTevent<IExactlyOnceTevent> wrappedTevent, CancellationToken cancellationToken)
   {
      //Captured before the first await: the commit hook must bind to the caller's unit of work even if the ambient has drifted in a continuation.
      var transaction = TheTransactionToPublishWithin(wrappedTevent);
      var subscriberIds = _peerRegistry.SubscriberIdsFor(wrappedTevent);
      var (saved, assignedSequenceNumbers) = await _storage.SaveTessageAsync(wrappedTevent, wrappedTevent.Tevent.Id, [..subscriberIds], cancellationToken).caf();
      EnqueueAtTheCommitOf(transaction, wrappedTevent, subscriberIds, saved, assignedSequenceNumbers);
   }

   ///<summary>The caller's transaction, which publishing <paramref name="wrappedTevent"/> writes its rows within.</summary>
   Transaction TheTransactionToPublishWithin(IPublisherTevent<IExactlyOnceTevent> wrappedTevent)
   {
      var transaction = Transaction.Current._assert().NotNull();
      this.Log().Debug($"Will publish tevent if transaction succeeds: {wrappedTevent.Tevent.Id} ({wrappedTevent.GetType().Name})");
      return transaction;
   }

   ///<summary>Has the saved tevent enqueued, when <paramref name="transaction"/> commits, on the live connection of each of<br/>
   /// <paramref name="subscriberIds"/>, the subscribers it was saved for, at the sequence number it was assigned for each.</summary>
   ///<remarks>The subscribers are the peer registry's remembered subscribers, never the live connections: a subscribing peer that is<br/>
   /// down at publish time still gets its receiver row, and the recovery backlog its next connection loads delivers the tevent on<br/>
   /// its return. A peer is another endpoint, so the registry never lists this one: the tevents it handles itself are dispatched to<br/>
   /// its participation handlers in-process.</remarks>
   void EnqueueAtTheCommitOf(Transaction transaction, IPublisherTevent<IExactlyOnceTevent> wrappedTevent, IReadOnlyList<EndpointId> subscriberIds, TransportTessage.OutGoing saved, IReadOnlyDictionary<EndpointId, long> assignedSequenceNumbers)
   {
      var dedupId = wrappedTevent.Tevent.Id;
      transaction.OnCommittedSuccessfully(() =>
      {
         //A connection registers its routes before starting delivery. Its stream reads the backlog before sending its
         //first head. A commit that missed the route is in that read; one that sees the route can enqueue now.
         //If both offer the row, the stream collapses them by sequence. Deliver only to the subscribers it was saved for.
         //bug: When the endpoint's stop stops the router between the save and the commit, SubscriberConnectionsFor throws here,
         //   after the commit, asserting the router isn't stopped. The caller's unit of work then fails although the tevent is
         //   in the outbox and is delivered at the next start, so a caller that retries publishes it twice. Seen on 2026-12-03,
         //   when a receiver's fatal stop stopped its host's other endpoints while a specification published to it.
         _tessagingRouter.SubscriberConnectionsFor(wrappedTevent)
                         .Where(connection => subscriberIds.Contains(connection.EndpointInformation.Id))
                         .ForEach(connection =>
                          {
                             this.Log().Debug($"OnCommittedSuccessfully: Delivering tevent {dedupId} to endpoint {connection.EndpointInformation.Id}");
                             connection.EnqueueForExactlyOnceDelivery(saved.AtSequence(assignedSequenceNumbers[connection.EndpointInformation.Id]));
                          });
      });
   }

   public async Task SendTransactionallyAsync(IExactlyOnceTommand exactlyOnceTommand, CancellationToken cancellationToken)
   {
      State.NotNull(Transaction.Current);
      //Captured before the first await: the commit hook must bind to the caller's unit of work even if the ambient has drifted in a continuation.
      var transaction = Transaction.Current;
      this.Log().Debug($"Will send tommand if transaction succeeds: {exactlyOnceTommand.Id} ({exactlyOnceTommand.GetType().Name})");

      //The tommand binds to its one specific receiver here, at send: every tessage between a sender and a receiver rides that
      //pair's single ordered, receiver-deduped delivery stream, which is what makes exactly-once in-order hold by construction.
      //(Routing at delivery time was tried and retracted: re-delivery could reach an endpoint whose inbox never saw the
      //tommand, breaking exactly-once across handler replacement - see src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md.)
      //The bind is a waiting send: with no bindable receiver right now - never-seen, or several remembered with none live -
      //it waits, within the endpoint's handler-availability patience, inside the caller's unit of work. Safe to wait here even
      //on SQLite, where the caller's open transaction holds the domain database's write gate: the recording that satisfies this
      //wait (RecordAdvertisementAsync) does not need that gate - its reads run unenlisted, and on sqlite the advertisement save
      //commits to the peer registry's own database behind its own gate (see the sqlite backend's
      //ISqlitePeerRegistryConnectionPool). Only stranding what a shrink renounced writes the domain database, so the one
      //recording that can queue behind this caller's open transaction is a replacement that both adds the awaited type and
      //renounces another - it lands when the blocking transaction completes, worst case this wait's own patience.
      var receiverId = await _handlerAvailability.AwaitBindableReceiverOfAsync(exactlyOnceTommand.GetType(), cancellationToken).caf();
      var (saved, assignedSequenceNumbers) = await _storage.SaveTessageAsync(exactlyOnceTommand, exactlyOnceTommand.Id, [receiverId], cancellationToken).caf();

      transaction.OnCommittedSuccessfully(() =>
      {
         //Registration precedes delivery start and the stream's backlog read. A commit that missed the route is
         //in that read; a commit that sees it enqueues now. Both offers collapse by sequence on the bound receiver.
         //bug: When the endpoint's stop stops the router between the save and the commit, LiveConnectionToHandlerFor throws
         //   here, after the commit, as SubscriberConnectionsFor does for a published tevent: see EnqueueAtTheCommitOf.
         var liveConnection = _tessagingRouter.LiveConnectionToHandlerFor(exactlyOnceTommand.GetType());
         if(liveConnection == null || !liveConnection.EndpointInformation.Id.Equals(receiverId)) return;
         this.Log().Debug($"OnCommittedSuccessfully: Delivering tommand {exactlyOnceTommand.Id} to endpoint {receiverId}");
         liveConnection.EnqueueForExactlyOnceDelivery(saved.AtSequence(assignedSequenceNumbers[receiverId]));
      });
   }

   bool _running = false;

   //The router's delivery lifecycle is not the outbox's to drive: it belongs to the distributed Tessaging core's component
   //(DistributedTessagingEndpointComponent), which starts delivery only after every endpoint's listening phase — by which time
   //this storage is initialized, so each connection's exactly-once stream can load its recovery backlog.
   public async Task StartAsync()
   {
      State.Assert(!_running);
      this.Log().Info("Starting");

      await _storage.StartAsync().caf();

      _running = true;
      this.Log().Info("Started");
   }

   public async Task StopAsync()
   {
      State.Assert(_running);
      //bug: An application-owned unit of work can save and commit an outbox row after the successor loaded its
      //   backlog. Close admission to new saves and join transactions already admitted before giving up ownership.
      _running = false;
      this.Log().Info("Stopped");
      await Task.CompletedTask.caf();
   }
}
