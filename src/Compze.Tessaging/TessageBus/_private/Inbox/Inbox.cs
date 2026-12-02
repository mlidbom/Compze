using Compze.Tessaging._private.EndpointCatalog;
using Compze.Contracts;
using Compze.Internals.SystemCE.TransactionsCE;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.TypeIdentifiers;
using JetBrains.Annotations;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Administration._private;
using Compze.Tessaging.Administration._private.Tevents;

namespace Compze.Tessaging.TessageBus._private.Inbox;

static class InboxRegistrar
{
   public static IComponentRegistrar Inbox(this IComponentRegistrar registrar)
      => registrar.Register(_private.Inbox.Inbox.RegisterWith);
}

#pragma warning disable CA1724 // Type name intentionally matches namespace concept
[UsedImplicitly] partial class Inbox : IInbox, IAsyncDisposable
{
   internal static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(
         Singleton.For<ITessageStorage>()
                  .CreatedBy((ITessagingSqlLayer.IInboxSqlLayer sqlLayer, EndpointConfiguration configuration, AdministrationSettings administration, EndpointProcessLock processLock)
                                => new InboxTessageStorage(sqlLayer, configuration.Id, administration, processLock)),
         Singleton.For<HandlerExecutionEngine>()
                  .CreatedBy((ITessagesInFlightTracker globalStateTracker, TessageHandlerExecutor executor, TessageHandlerRoster roster, IScopeFactory scopeFactory, ITessageStorage storage, ITaskRunner taskRunner, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, EndpointConfiguration configuration)
                                => new HandlerExecutionEngine(globalStateTracker, executor, roster, scopeFactory, storage, taskRunner, retryPolicy, administrationTevents, configuration.Id)),
         //One registration for both services: a second registration handing out the same instance has the container
         //dispose it a second time, out of the order the components were created in.
         Singleton.For<IInbox, IInboxAdministration>()
                  .CreatedBy((HandlerExecutionEngine handlerExecutionEngine, ITessageStorage tessageStorage, TeventObservationDispatcher observationDispatcher, AdministrationTeventDispatcher administrationTevents, ITaskRunner taskRunner, ITypeMap typeMap, ITessagingSerializer serializer)
                                => new Inbox(handlerExecutionEngine, tessageStorage, observationDispatcher, administrationTevents, taskRunner, typeMap, serializer))
      );

   readonly HandlerExecutionEngine _handlerExecutionEngine;

   readonly ITessageStorage _storage;

   readonly TeventObservationDispatcher _observationDispatcher;
   readonly ITypeMap _typeMap;
   readonly ITessagingSerializer _serializer;
   readonly RepublishingOfTheTessagesMarkedFailed _republishingOfTheTessagesMarkedFailed;
   readonly RunOnce _disposal = new();

   internal Inbox(HandlerExecutionEngine handlerExecutionEngine, ITessageStorage tessageStorage, TeventObservationDispatcher observationDispatcher, AdministrationTeventDispatcher administrationTevents, ITaskRunner taskRunner, ITypeMap typeMap, ITessagingSerializer serializer)
   {
      _handlerExecutionEngine = handlerExecutionEngine;
      _storage = tessageStorage;
      _observationDispatcher = observationDispatcher;
      _typeMap = typeMap;
      _serializer = serializer;
      _republishingOfTheTessagesMarkedFailed = new RepublishingOfTheTessagesMarkedFailed(tessageStorage, typeMap, serializer, administrationTevents, taskRunner);
   }

   public async Task StartAsync()
   {
      this.Log().Info("Starting");
      _handlerExecutionEngine.Start();
      await _storage.StartAsync().caf();
      await ReEnqueueUnHandledTessagesAsync().caf();
      _handlerExecutionEngine.StartAdmittingTessagesSentToItself();
      _republishingOfTheTessagesMarkedFailed.Start();
      this.Log().Info("Started");
   }

   //The recovery scan: a hard crash between a tessage's admission and its handler-commit leaves the row UnHandled with no
   //redelivery coming - the sender was acknowledged at admission - so re-enqueueing such rows at start is what makes the
   //acknowledged-means-will-be-handled contract hold across crashes. Runs in the endpoint's listening phase, before the
   //transport server starts serving, so the backlog enters the engine ahead of anything newly arriving and per-pair handling
   //order survives the crash; the handling claim makes any double-enqueue this could ever race into a clean skip.
   //Observation is deliberately not re-dispatched: a recovered tessage was already registered once, and the dedup that
   //shields observers from redeliveries shields them from its re-registration too. A recovered tessage's retries go on from the
   //failed tries and the failing time its row recorded, so a restart neither resets them nor counts the time the endpoint was down.
   async Task ReEnqueueUnHandledTessagesAsync()
   {
      var unHandled = await _storage.GetUnHandledTessagesAsync().caf();
      if(unHandled.Count == 0) return;

      this.Log().Info($"Recovery scan: re-enqueueing {unHandled.Count} admitted but unhandled tessage(s) for handling.");
      foreach(var tessage in unHandled)
         _handlerExecutionEngine.Enqueue(AsTransportTessage(tessage), tessage.SenderEndpointId, HandlingFailuresSoFar.RecordedFor(tessage));
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query) =>
      await _storage.GetFailedTessagesAsync(query, CancellationToken.None).caf();

   //The row and the line change in one turn, so that the tessage is never marked failed while the line holds it. Only the
   //retry that made the row unhandled again enqueues it: a second one finds the line holding it, or the row not marked failed,
   //and does nothing.
   public async Task RetryAsync(TessageId tessageId) =>
      await _handlerExecutionEngine.RetryInTurnAsync(tessageId, async stopping =>
      {
         if(await _storage.TryMarkForRetryAsync(tessageId, stopping).caf() is not {} retried) return;

         this.Log().Info($"Retrying tessage {tessageId}, which was marked failed.");
         _handlerExecutionEngine.EnqueueRetried(AsTransportTessage(retried), retried.SenderEndpointId, HandlingFailuresSoFar.RecordedFor(retried));
      }).caf();

   TransportTessage.InComing AsTransportTessage(ITessagingSqlLayer.UnHandledTessage tessage) =>
      new(tessage.SerializedTessage, tessage.TypeId.CanonicalString, tessage.TessageId, _typeMap, _serializer);

   public async Task ReceiveAsync(TransportTessage.InComing tessage)
   {
      this.Log().Debug($"Receiving {tessage.TessageTypeEnum} tessage {tessage.TessageId}");
      var saveResult = await _storage.SaveIncomingTessageAsync(tessage).caf();

      switch(saveResult)
      {
         case ITessagingSqlLayer.SaveTessageResult.Duplicate:
            //The dedup shields observers too: observation is dispatched only on a tessage's first registration, never for a redelivery.
            this.Log().Debug($"Skipping duplicate tessage {tessage.TessageId}");
            return;
         case ITessagingSqlLayer.SaveTessageResult.RefusedAwaitingItsPredecessor:
            //The refusal travels back over the transport as this delivery's failure; the sender's sequence-ordered retry
            //redelivers the stream in order, predecessor first.
            throw new TessageRefusedAwaitingItsPredecessorException(tessage);
      }

      //Observation queues at registration: after dedup - so the dedup shields observers from redeliveries - and before the
      //transactional processing the engine schedules. The arriving tevent is already a committed fact on its publisher, so
      //committed-facts-only holds by construction; dispatch is off-thread, per-observer FIFO. Deserialization-frugal: the wrapper
      //type on the envelope answers whether observers match, so an arriving tevent nothing observes is never deserialized here.
      if(tessage.TessageTypeEnum == TransportTessageType.ExactlyOnceTevent && _observationDispatcher.AnyTeventObserversFor(tessage.TessageTypeId.Type))
         _observationDispatcher.QueueForObservers(PublisherTevent.Wrapped((ITevent)tessage.DeserializeTessageAndCacheForNextCall()));

      _handlerExecutionEngine.Enqueue(tessage, tessage.DeliveryStreamPosition._assert().NotNull().SenderEndpointId, HandlingFailuresSoFar.None);
   }

   public async Task AdmitTommandSentToItselfAsync(IExactlyOnceTommand tommand, CancellationToken cancellationToken)
   {
      State.NotNull(Transaction.Current);
      //Captured before the first await: the hooks must bind to the sender's unit of work even if the ambient has drifted in a continuation.
      var transaction = Transaction.Current;
      this.Log().Debug($"Admitting tommand {tommand.Id} ({tommand.GetType().Name}), sent by the endpoint to itself, to be handled once its sender commits");

      var admission = _handlerExecutionEngine.BeginAdmittingATessageSentToItself();
      //Registered before the row is written, so the admission ends however the sender's transaction does.
      transaction.OnCommittedSuccessfully(admission.ItsSenderCommitted);
      transaction.OnCompletedWithoutCommitting(admission.ItsSenderDidNotCommit);

      //The handler gets the tommand as its row holds it, as it would after a restart, never the instance the sender holds.
      var tessage = new TransportTessage.InComing(_serializer.SerializeTessage(tommand), _typeMap.GetId(tommand.GetType()).CanonicalString, tommand.Id, _typeMap, _serializer);
      await _storage.SaveTessageSentToItselfAsync(tessage, cancellationToken).caf();
      admission.TakeAPlaceInTheLine(tessage);
   }

   public Task StopAdmittingTessagesSentToItselfAsync() => _handlerExecutionEngine.StopAdmittingTessagesSentToItselfAsync();

   public async Task DrainAndStopHandlingAsync(CancellationToken cancellationToken)
   {
      await _republishingOfTheTessagesMarkedFailed.StopAsync().caf();
      await _handlerExecutionEngine.DrainAndStopHandlingAsync(cancellationToken).caf();
   }

   public CancellationTokenRegistration StopHandlingWhenCancelled(CancellationToken cancellationToken) => _handlerExecutionEngine.StopHandlingWhenCancelled(cancellationToken);

   public async ValueTask DisposeAsync()
   {
      if(!_disposal.IsFirstCall()) return;

      this.Log().Debug("Disposing");
      await _republishingOfTheTessagesMarkedFailed.StopAsync().caf();
      _republishingOfTheTessagesMarkedFailed.Dispose();
      await _handlerExecutionEngine.DisposeAsync().caf();
   }
}
