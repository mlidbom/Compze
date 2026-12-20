using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging.TessageBus._internal;
using Compze.Threading.ResourceAccess;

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
                                  .CreatedBy((ITessageStorage tessageStorage, IPeerRegistry peerRegistry, IHandlerAvailability handlerAvailability, Numbering numbering, Forgetting forgetting)
                                                => new Outbox(tessageStorage, peerRegistry, handlerAvailability, numbering, forgetting)));
      //The outbox's numbering, which each committed unit of work wakes, and which hands each delivery stream the tessages it numbers for the stream's receiver.
      registrar.Register(Singleton.For<Numbering>().CreatedBy((ITessageStorage tessageStorage, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner) => new Numbering(tessageStorage, tessagesInFlightTracker, taskRunner)));
      //The outbox's forgetting, which each delivery stream has forget what its receiver has received.
      registrar.Register(Singleton.For<Forgetting>().CreatedBy((ITessageStorage tessageStorage, ITaskRunner taskRunner, TimeProvider clock) => new Forgetting(tessageStorage, taskRunner, clock)));
      //Wiring the outbox is what wires the endpoint's exactly-once tevent delivery: the outbox joins the delivery-leg set the IUnitOfWorkTeventPublisher routes through...
      registrar.Register(Singleton.ForSet<IExactlyOnceTeventDeliveryLeg>().CreatedBy((IOutbox outbox) => outbox));
      //...and what grants the router's connections their exactly-once delivery streams, backed by the outbox's storage: on an endpoint without the outbox this set is empty and connections carry no such stream (see TessagingConnection).
      registrar.Register(Singleton.ForSet<TessagingConnection.ExactlyOnceDeliveryStream.Factory>().CreatedBy((ITessageStorage tessageStorage, Numbering numbering, Forgetting forgetting) => new TessagingConnection.ExactlyOnceDeliveryStream.Factory(tessageStorage, numbering, forgetting)));
      //...and the outbox's side of the peer lifecycle: the peer registry notifies the observer set on every recorded advertisement, and this member keeps the undelivered rows consistent with what each peer's advertisement declares. An endpoint without the outbox contributes nothing.
      registrar.Register(Singleton.ForSet<IPeerLifecycleObserver>().CreatedBy((ITessageStorage tessageStorage, TeventTypeClosures teventTypeClosures) => new PeerLifecycleObserver(tessageStorage, teventTypeClosures)));
      registrar.Register(TessageStorage.RegisterWith);
   }

   readonly ITessageStorage _storage;
   readonly IPeerRegistry _peerRegistry;
   readonly IHandlerAvailability _handlerAvailability;
   readonly Numbering _numbering;
   readonly Forgetting _forgetting;

   ///<summary>What each unit of work that has yet to complete publishes or sends through the outbox, by its transaction's local identifier.</summary>
   readonly IThreadShared<Dictionary<string, SavesOfAUnitOfWork>> _uncommittedUnitsOfWork = IThreadShared.New(new Dictionary<string, SavesOfAUnitOfWork>());

   Outbox(ITessageStorage tessageStorage, IPeerRegistry peerRegistry, IHandlerAvailability handlerAvailability, Numbering numbering, Forgetting forgetting)
   {
      _numbering = numbering;
      _forgetting = forgetting;
      _storage = tessageStorage;
      _peerRegistry = peerRegistry;
      _handlerAvailability = handlerAvailability;
   }

   public void PublishTransactionally(IPublisherTevent<IExactlyOnceTevent> wrappedTevent)
   {
      var savesOfItsUnitOfWork = SavesOfTheUnitOfWorkThatPublishes(wrappedTevent);
      savesOfItsUnitOfWork.Add(new Save(_storage.TheWireRepresentationOf(wrappedTevent, wrappedTevent.Tevent.Id), _peerRegistry.SubscriberIdsFor(wrappedTevent)));
   }

   public Task PublishTransactionallyAsync(IPublisherTevent<IExactlyOnceTevent> wrappedTevent, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      PublishTransactionally(wrappedTevent);
      return Task.CompletedTask;
   }

   SavesOfAUnitOfWork SavesOfTheUnitOfWorkThatPublishes(IPublisherTevent<IExactlyOnceTevent> wrappedTevent)
   {
      this.Log().Debug($"Will publish tevent if transaction succeeds: {wrappedTevent.Tevent.Id} ({wrappedTevent.GetType().Name})");
      return SavesOfTheAmbientUnitOfWork();
   }

   public void SendTransactionally(IAtLeastOnceTommand tommand, CancellationToken cancellationToken)
   {
      var savesOfItsUnitOfWork = SavesOfTheUnitOfWorkThatSends(tommand);
      var receiverId = _handlerAvailability.AwaitBindableReceiverOf(tommand.GetType(), cancellationToken);
      cancellationToken.ThrowIfCancellationRequested();
      savesOfItsUnitOfWork.Add(new Save(_storage.TheWireRepresentationOf(tommand, tommand.Id), [receiverId]));
   }

   public async Task SendTransactionallyAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken)
   {
      //Found before the first await: the tommand must be saved in the caller's unit of work even if the ambient has drifted in a continuation.
      var savesOfItsUnitOfWork = SavesOfTheUnitOfWorkThatSends(tommand);
      var receiverId = await _handlerAvailability.AwaitBindableReceiverOfAsync(tommand.GetType(), cancellationToken).caf();
      cancellationToken.ThrowIfCancellationRequested();
      savesOfItsUnitOfWork.Add(new Save(_storage.TheWireRepresentationOf(tommand, tommand.Id), [receiverId]));
   }

   SavesOfAUnitOfWork SavesOfTheUnitOfWorkThatSends(IAtLeastOnceTommand tommand)
   {
      this.Log().Debug($"Will send tommand if transaction succeeds: {tommand.Id} ({tommand.GetType().Name})");
      return SavesOfTheAmbientUnitOfWork();
   }

   ///<summary>What the ambient unit of work publishes and sends through the outbox, which it writes as the unit of work prepares to commit.</summary>
   SavesOfAUnitOfWork SavesOfTheAmbientUnitOfWork()
   {
      var unitOfWork = Transaction.Current._assert().NotNull();
      var identifier = unitOfWork.TransactionInformation.LocalIdentifier;
      var (saves, isNew) = _uncommittedUnitsOfWork.Locked(units =>
      {
         if(units.TryGetValue(identifier, out var existing)) return (existing, false);
         var created = new SavesOfAUnitOfWork(this, identifier);
         units.Add(identifier, created);
         return (created, true);
      });
      if(isNew) saves.EnlistInTheUnitOfWork();
      return saves;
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
      _numbering.Start();
      _forgetting.Start();

      _running = true;
      this.Log().Info("Started");
   }

   public async Task StopAsync()
   {
      State.Assert(_running);
      //A unit of work may still save and commit rows after this: the endpoint's stop closes the engine's admission of units of
      //work, which refuses every send or publish that would begin, and joins those admitted, before it gives up its process
      //lock. So every row is written before the endpoint's next process loads its backlog.
      _running = false;
      await _numbering.StopAsync().caf();
      await _forgetting.StopAsync().caf();
      this.Log().Info("Stopped");
   }
}
