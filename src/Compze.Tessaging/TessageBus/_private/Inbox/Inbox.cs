using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.Internals.Contracts;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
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

   ///<summary>Registers the <see cref="IOrderingPartitions"/> of an endpoint that declares an ordering partitioner.</summary>
   public static IComponentRegistrar OrderingPartitions(this IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IOrderingPartitions>().CreatedBy((Inbox.HandlerExecutionEngine handling) => new OrderingPartitions(handling)));
}

#pragma warning disable CA1724 // Type name intentionally matches namespace concept
[UsedImplicitly] partial class Inbox : IInbox, IAsyncDisposable
{
   internal static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(
         Scoped.For<TommandAttemptScope>().CreatedBy(() => new TommandAttemptScope()),
         Scoped.For<ITommandHandlingAttempt>().CreatedBy((TommandAttemptScope scope) => scope.Attempt),
         Singleton.For<NonTransactionalTommandRunner>()
                  .CreatedBy((ITessagingSqlLayer.IInboxSqlLayer sql, IScopeFactory scopes, InboxClock clock, EndpointId id, AdministrationTeventDispatcher administration, TessagingSerializer serializer, TommandRunnerLockDomain lockDomain)
                                => new NonTransactionalTommandRunner(sql, scopes, clock, id, administration, serializer, lockDomain)),
         Singleton.For<ITessageStorage>()
                  .CreatedBy((ITessagingSqlLayer.IInboxSqlLayer sqlLayer, EndpointConfiguration configuration, InboxClock clock, EndpointProcessLock processLock)
                                => new InboxTessageStorage(sqlLayer, configuration.Id, clock, processLock)),
         Singleton.For<HandlerExecutionEngine>()
                  .CreatedBy((ITessagesInFlightTracker globalStateTracker, TessageHandlerExecutor executor, TessageHandlerMap handlerMap, OrderingPartitioner orderingPartitioner, IScopeFactory scopeFactory, ITessageStorage storage, ITaskRunner taskRunner, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, EndpointConfiguration configuration, InboxClock clock)
                                => new HandlerExecutionEngine(globalStateTracker, executor, handlerMap, orderingPartitioner, scopeFactory, storage, taskRunner, retryPolicy, administrationTevents, configuration.Id, clock)),
         //One registration prevents the container from disposing the same instance twice.
         Singleton.For<IInbox, IInboxAdministration>()
                  .CreatedBy((HandlerExecutionEngine handlerExecutionEngine, ITessageStorage tessageStorage, TeventObservationDispatcher observationDispatcher, AdministrationTeventDispatcher administrationTevents, ITaskRunner taskRunner, ITypeMap typeMap, TessagingSerializer serializer, FatalFailures fatalFailures, EndpointConfiguration configuration)
                                => new Inbox(handlerExecutionEngine, tessageStorage, observationDispatcher, administrationTevents, taskRunner, typeMap, serializer, fatalFailures, configuration))
      );

   readonly HandlerExecutionEngine _handlerExecutionEngine;

   readonly ITessageStorage _storage;

   readonly ITypeMap _typeMap;
   readonly TessagingSerializer _serializer;
   readonly IncomingTessageRegistration _incomingTessageRegistration;
   readonly FailureNotificationRepublisher _failureNotificationRepublisher;
   readonly RunOnce _disposal = new();

   ///<summary>What each unit of work that has yet to complete sends the endpoint itself, by its transaction's local identifier.</summary>
   readonly IThreadShared<Dictionary<string, UnitOfWorkBatch>> _batchesByTransactionId = IThreadShared.New(new Dictionary<string, UnitOfWorkBatch>());

   internal Inbox(HandlerExecutionEngine handlerExecutionEngine, ITessageStorage tessageStorage, TeventObservationDispatcher observationDispatcher, AdministrationTeventDispatcher administrationTevents, ITaskRunner taskRunner, ITypeMap typeMap, TessagingSerializer serializer, FatalFailures fatalFailures, EndpointConfiguration configuration)
   {
      _handlerExecutionEngine = handlerExecutionEngine;
      _storage = tessageStorage;
      _typeMap = typeMap;
      _serializer = serializer;
      _incomingTessageRegistration = new IncomingTessageRegistration(tessageStorage, observationDispatcher, handlerExecutionEngine, fatalFailures, configuration);
      _failureNotificationRepublisher = new FailureNotificationRepublisher(tessageStorage, typeMap, serializer, administrationTevents, taskRunner);
   }

   public async Task OpenAsync(CancellationToken cancellationToken)
   {
      this.Log().Info("Opening");
      _handlerExecutionEngine.Start();
      await _storage.StartAsync().caf();
      await _handlerExecutionEngine.OpenTommandRunnerAsync(cancellationToken).caf();
      this.Log().Info("Opened");
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.UnhandledTessage>> GetUnhandledTessagesAsync(CancellationToken cancellationToken) => await _storage.GetUnhandledTessagesAsync(cancellationToken).caf();

   public void Recover(IReadOnlyList<ITessagingSqlLayer.UnhandledTessage> unhandled)
   {
      RequeueUnhandledTessages(unhandled);
      _handlerExecutionEngine.OpenSelfSendAdmission();
   }

   ///<summary>Recovers admitted tessages whose handling did not commit. The sender can already have an acknowledgement<br/>
   /// and therefore has no reason to redeliver. Recovery runs before the transport starts serving, so older<br/>
   /// tessages precede new arrivals. The handling transaction prevents duplicate execution.<br/>
   /// Observers receive only first registrations. Recovery resumes the stored failed handling attempt count<br/>
   /// and failing duration, excluding downtime.</summary>
   void RequeueUnhandledTessages(IReadOnlyList<ITessagingSqlLayer.UnhandledTessage> unhandled)
   {
      if(unhandled.Count == 0) return;

      this.Log().Info($"Recovery scan: re-enqueueing {unhandled.Count} admitted but unhandled tessage(s) for handling.");
      foreach(var tessage in unhandled)
         _handlerExecutionEngine.Enqueue(AsTransportTessage(tessage), tessage.SenderEndpointId, HandlingFailureHistory.FromStoredTessage(tessage));
   }

   public void StartHandling()
   {
      _handlerExecutionEngine.StartHandling();
      _failureNotificationRepublisher.Start();
      this.Log().Info("Handling");
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken) =>
      await _storage.GetFailedTessagesAsync(query, cancellationToken).caf();

   ///<summary>Serializes the row update with the ready queue update. Only the retry that changes the row to unhandled<br/>
   /// enqueues it. Subsequent retries skip a queued tessage or a row no longer marked failed. The retry of a tessage whose type is<br/>
   /// gone from the endpoint's code throws, and leaves the tessage marked failed.</summary>
   public async Task RetryAsync(TessageId tessageId, CancellationToken cancellationToken) =>
      await _handlerExecutionEngine.RetryExclusivelyAsync(tessageId, async linkedCancellation =>
      {
         await AssertTypeOfFailedTessageIsNotGoneAsync(tessageId, linkedCancellation).caf();
         if(await _storage.TryMarkForRetryAsync(tessageId, linkedCancellation).caf() is not {} retried) return;

         this.Log().Info($"Retrying tessage {tessageId}, which was marked failed.");
         _handlerExecutionEngine.EnqueueRetried(AsTransportTessage(retried), retried.SenderEndpointId, HandlingFailureHistory.FromStoredTessage(retried));
      }, cancellationToken).caf();

   async Task AssertTypeOfFailedTessageIsNotGoneAsync(TessageId tessageId, CancellationToken cancellationToken)
   {
      if((await _storage.GetFailedTessagesAsync(FailedTessagesQuery.WithId(tessageId), cancellationToken).caf()).SingleOrDefault() is not {} failed) return;
      State.Assert(!failed.Type.IsGone, $"Tessage {tessageId} can't be retried: this endpoint's code doesn't have, or doesn't map, the type {failed.Type.GoneType.Name}. The tessage is still marked failed, and can be retried once the endpoint has the type again.");
   }

   TransportTessage.Incoming AsTransportTessage(ITessagingSqlLayer.UnhandledTessage tessage) =>
      new(tessage.SerializedTessage, tessage.Type.StoredType.CanonicalString, tessage.TessageId, _typeMap, _serializer);

   public Task ReceiveAsync(IReadOnlyList<TransportTessage.Incoming> tessages) => _incomingTessageRegistration.RegisterAsync(tessages);

   public void AdmitSelfSentTommand(IAtLeastOnceTommand tommand)
   {
      var (admission, tessage) = StartSelfSendAdmission(tommand);
      GetAmbientUnitOfWorkBatch().Add(admission, tessage);
   }

   public Task AdmitSelfSentTommandAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      AdmitSelfSentTommand(tommand);
      return Task.CompletedTask;
   }

   ///<summary>The admissions of the tommands the ambient unit of work sends the endpoint, which it writes as the unit of work<br/>
   /// prepares to commit.</summary>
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

   ///<summary>Starts admitting a self-sent <paramref name="tommand"/> and serializes it in the sender's transaction.</summary>
   (HandlerExecutionEngine.Coordinator.SelfSendAdmission Admission, TransportTessage.Incoming Tessage) StartSelfSendAdmission(IAtLeastOnceTommand tommand)
   {
      var transaction = Transaction.Current._assert().NotNull();
      this.Log().Debug($"Admitting tommand {tommand.Id} ({tommand.GetType().Name}), sent by the endpoint to itself, to be handled once its sender commits");

      //Register for completion before writing the row so rollback ends the admission too.
      var admission = _handlerExecutionEngine.StartSelfSendAdmission(DescribeSelfSentTommand(tommand), transaction);

      //The handler gets the tommand as its row holds it, as it would after a restart, never the instance the sender holds.
      return (admission, new TransportTessage.Incoming(_serializer.SerializeTessage(tommand), _typeMap.GetId(tommand.GetType()).CanonicalString, tommand.Id, _typeMap, _serializer));
   }

   ///<summary>Describes the tommand or scheduled tevent while shutdown waits for its sender transaction.</summary>
   string DescribeSelfSentTommand(IAtLeastOnceTommand tommand) =>
      tommand is ScheduledTeventPublication publication
         ? $"the tevent {_typeMap.GetId(publication.TeventTypeId).Type.FullName}, scheduled for later publication"
         : $"the tommand {tommand.GetType().FullName}";

   public Task CloseTommandRunnerAfterJoiningAsync() => _handlerExecutionEngine.CloseTommandRunnerAfterJoiningAsync();

   public Task CloseSelfSendAdmissionAsync(Action<IReadOnlyList<string>> reportPendingUnitsOfWork) => _handlerExecutionEngine.CloseSelfSendAdmissionAsync(reportPendingUnitsOfWork);

   public async Task DrainAndStopHandlingAsync(CancellationToken cancellationToken)
   {
      await _failureNotificationRepublisher.StopAsync().caf();
      await _handlerExecutionEngine.DrainAndStopHandlingAsync(cancellationToken).caf();
   }

   public CancellationTokenRegistration StopHandlingWhenCancelled(CancellationToken cancellationToken) => _handlerExecutionEngine.StopHandlingWhenCancelled(cancellationToken);

   public async ValueTask DisposeAsync()
   {
      if(!_disposal.IsFirstCall()) return;

      this.Log().Debug("Disposing");
      await _failureNotificationRepublisher.StopAsync().caf();
      _failureNotificationRepublisher.Dispose();
      await _handlerExecutionEngine.DisposeAsync().caf();
   }
}
