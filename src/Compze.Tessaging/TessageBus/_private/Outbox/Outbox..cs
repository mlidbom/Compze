using System.Transactions;
using Compze.Internals.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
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
                                  .CreatedBy((ITessageStorage tessageStorage, IPeerRegistry peerRegistry, IHandlerAvailability handlerAvailability, Numbering numbering, Cleanup cleanup)
                                                => new Outbox(tessageStorage, peerRegistry, handlerAvailability, numbering, cleanup)));
      //Each commit triggers numbering. Each live delivery stream receives the numbered tessages for its receiver.
      registrar.Register(Singleton.For<Numbering>().CreatedBy((ITessageStorage tessageStorage, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner) => new Numbering(tessageStorage, tessagesInFlightTracker, taskRunner)));
      //Each delivery stream requests cleanup after marking a batch as received.
      registrar.Register(Singleton.For<Cleanup>().CreatedBy((ITessageStorage tessageStorage, ITaskRunner taskRunner, TimeProvider clock) => new Cleanup(tessageStorage, taskRunner, clock)));
      //The outbox handles exactly-once tevent delivery for the unit of work.
      registrar.Register(Singleton.ForSet<IExactlyOnceTeventDeliveryLeg>().CreatedBy((IOutbox outbox) => outbox));
      //Only endpoints with an outbox register exactly-once delivery streams.
      registrar.Register(Singleton.ForSet<TessagingConnection.ExactlyOnceDeliveryStream.Factory>().CreatedBy((ITessageStorage tessageStorage, Numbering numbering, Cleanup cleanup) => new TessagingConnection.ExactlyOnceDeliveryStream.Factory(tessageStorage, numbering, cleanup)));
      //Reconcile pending deliveries with each peer advertisement.
      registrar.Register(Singleton.ForSet<IPeerLifecycleObserver>().CreatedBy((ITessageStorage tessageStorage, TeventTypeClosures teventTypeClosures) => new PeerLifecycleObserver(tessageStorage, teventTypeClosures)));
      registrar.Register(TessageStorage.RegisterWith);
   }

   readonly ITessageStorage _storage;
   readonly IPeerRegistry _peerRegistry;
   readonly IHandlerAvailability _handlerAvailability;
   readonly Numbering _numbering;
   readonly Cleanup _cleanup;

   ///<summary>What each unit of work that has yet to complete publishes or sends through the outbox, by its transaction's local identifier.</summary>
   readonly IThreadShared<Dictionary<string, UnitOfWorkBatch>> _batchesByTransactionId = IThreadShared.New(new Dictionary<string, UnitOfWorkBatch>());

   Outbox(ITessageStorage tessageStorage, IPeerRegistry peerRegistry, IHandlerAvailability handlerAvailability, Numbering numbering, Cleanup cleanup)
   {
      _numbering = numbering;
      _cleanup = cleanup;
      _storage = tessageStorage;
      _peerRegistry = peerRegistry;
      _handlerAvailability = handlerAvailability;
   }

   public void PublishTransactionally(IPublisherTevent<IExactlyOnceTevent> wrappedTevent)
   {
      var batch = GetPublicationBatch(wrappedTevent);
      batch.Add(new PendingWrite(_storage.CreateWireRepresentation(wrappedTevent, wrappedTevent.Tevent.Id), _peerRegistry.GetSubscriberIds(wrappedTevent)));
   }

   public Task PublishTransactionallyAsync(IPublisherTevent<IExactlyOnceTevent> wrappedTevent, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      PublishTransactionally(wrappedTevent);
      return Task.CompletedTask;
   }

   UnitOfWorkBatch GetPublicationBatch(IPublisherTevent<IExactlyOnceTevent> wrappedTevent)
   {
      this.Log().Debug($"Will publish tevent if transaction succeeds: {wrappedTevent.Tevent.Id} ({wrappedTevent.GetType().Name})");
      return GetAmbientUnitOfWorkBatch();
   }

   public void SendTransactionally(IAtLeastOnceTommand tommand, CancellationToken cancellationToken)
   {
      var batch = GetSendBatch(tommand);
      var receiverId = _handlerAvailability.AwaitBindableReceiver(tommand.GetType(), cancellationToken);
      cancellationToken.ThrowIfCancellationRequested();
      batch.Add(new PendingWrite(_storage.CreateWireRepresentation(tommand, tommand.Id), [receiverId]));
   }

   public async Task SendTransactionallyAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken)
   {
      //Capture the caller's batch before the first await. The ambient transaction can change in a continuation.
      var batch = GetSendBatch(tommand);
      var receiverId = await _handlerAvailability.AwaitBindableReceiverAsync(tommand.GetType(), cancellationToken).caf();
      cancellationToken.ThrowIfCancellationRequested();
      batch.Add(new PendingWrite(_storage.CreateWireRepresentation(tommand, tommand.Id), [receiverId]));
   }

   UnitOfWorkBatch GetSendBatch(IAtLeastOnceTommand tommand)
   {
      this.Log().Debug($"Will send tommand if transaction succeeds: {tommand.Id} ({tommand.GetType().Name})");
      return GetAmbientUnitOfWorkBatch();
   }

   ///<summary>What the ambient unit of work publishes and sends through the outbox, which it writes as the unit of work prepares to commit.</summary>
   UnitOfWorkBatch GetAmbientUnitOfWorkBatch()
   {
      var unitOfWork = Transaction.Current._assert().NotNull();
      var identifier = unitOfWork.TransactionInformation.LocalIdentifier;
      var (batch, isNew) = _batchesByTransactionId.Locked(units =>
      {
         if(units.TryGetValue(identifier, out var existing)) return (existing, false);
         var created = new UnitOfWorkBatch(this, identifier);
         units.Add(identifier, created);
         return (created, true);
      });
      if(isNew) batch.EnlistInUnitOfWork();
      return batch;
   }

   enum Phase
   {
      NotStarted,
      Started,
      Stopped
   }

   Phase _phase;

   ///<summary>Starts the outbox while the endpoint opens its inbox. Once storage is ready, <see cref="StopAsync"/> owns<br/>
   /// the shutdown of both workers, even if only one starts.</summary>
   public async Task StartAsync()
   {
      State.Assert(_phase == Phase.NotStarted);
      this.Log().Info("Starting");

      await _storage.StartAsync().caf();
      _phase = Phase.Started;
      _numbering.Start();
      _cleanup.Start();
      this.Log().Info("Started");
   }

   public async Task StopAsync()
   {
      if(_phase == Phase.NotStarted) return;
      State.Assert(_phase == Phase.Started);
      //Admitted units of work can still commit. Before releasing the process lock, the endpoint rejects new sends and
      //publications and waits for admitted units of work to finish. The next process therefore loads the entire backlog.
      _phase = Phase.Stopped;
      await Task.WhenAll(_numbering.StopAsync(), _cleanup.StopAsync()).caf();
      this.Log().Info("Stopped");
   }
}
