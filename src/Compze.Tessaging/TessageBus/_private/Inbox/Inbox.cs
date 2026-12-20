using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.Contracts;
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
                  .CreatedBy((ITessagesInFlightTracker globalStateTracker, TessageHandlerExecutor executor, TessageHandlerRoster roster, OrderingPartitioner orderingPartitioner, IScopeFactory scopeFactory, ITessageStorage storage, ITaskRunner taskRunner, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, EndpointConfiguration configuration, InboxClock clock)
                                => new HandlerExecutionEngine(globalStateTracker, executor, roster, orderingPartitioner, scopeFactory, storage, taskRunner, retryPolicy, administrationTevents, configuration.Id, clock)),
         //One registration for both services: a second registration handing out the same instance has the container
         //dispose it a second time, out of the order the components were created in.
         Singleton.For<IInbox, IInboxAdministration>()
                  .CreatedBy((HandlerExecutionEngine handlerExecutionEngine, ITessageStorage tessageStorage, TeventObservationDispatcher observationDispatcher, AdministrationTeventDispatcher administrationTevents, ITaskRunner taskRunner, ITypeMap typeMap, TessagingSerializer serializer, FatalFailures fatalFailures, EndpointConfiguration configuration)
                                => new Inbox(handlerExecutionEngine, tessageStorage, observationDispatcher, administrationTevents, taskRunner, typeMap, serializer, fatalFailures, configuration))
      );

   readonly HandlerExecutionEngine _handlerExecutionEngine;

   readonly ITessageStorage _storage;

   readonly ITypeMap _typeMap;
   readonly TessagingSerializer _serializer;
   readonly RegistrationOfArrivingTessages _registrationOfArrivingTessages;
   readonly RepublishingOfTheTessagesMarkedFailed _republishingOfTheTessagesMarkedFailed;
   readonly RunOnce _disposal = new();

   ///<summary>What each unit of work that has yet to complete sends the endpoint itself, by its transaction's local identifier.</summary>
   readonly IThreadShared<Dictionary<string, AdmissionsOfAUnitOfWork>> _uncommittedUnitsOfWork = IThreadShared.New(new Dictionary<string, AdmissionsOfAUnitOfWork>());

   internal Inbox(HandlerExecutionEngine handlerExecutionEngine, ITessageStorage tessageStorage, TeventObservationDispatcher observationDispatcher, AdministrationTeventDispatcher administrationTevents, ITaskRunner taskRunner, ITypeMap typeMap, TessagingSerializer serializer, FatalFailures fatalFailures, EndpointConfiguration configuration)
   {
      _handlerExecutionEngine = handlerExecutionEngine;
      _storage = tessageStorage;
      _typeMap = typeMap;
      _serializer = serializer;
      _registrationOfArrivingTessages = new RegistrationOfArrivingTessages(tessageStorage, observationDispatcher, handlerExecutionEngine, fatalFailures, configuration);
      _republishingOfTheTessagesMarkedFailed = new RepublishingOfTheTessagesMarkedFailed(tessageStorage, typeMap, serializer, administrationTevents, taskRunner);
   }

   public async Task OpenAsync(CancellationToken cancellationToken)
   {
      this.Log().Info("Opening");
      _handlerExecutionEngine.Start();
      await _storage.StartAsync().caf();
      await _handlerExecutionEngine.OpenTommandRunnerAsync(cancellationToken).caf();
      await ReEnqueueUnHandledTessagesAsync(cancellationToken).caf();
      _handlerExecutionEngine.StartAdmittingTessagesSentToItself();
      this.Log().Info("Opened");
   }

   public void StartHandling()
   {
      _handlerExecutionEngine.StartHandling();
      _republishingOfTheTessagesMarkedFailed.Start();
      this.Log().Info("Handling");
   }

   //The recovery scan: a hard crash between a tessage's admission and its handler-commit leaves the row UnHandled with no
   //redelivery coming - the sender was acknowledged at admission - so re-enqueueing such rows at start is what makes the
   //acknowledged-means-will-be-handled contract hold across crashes. Runs in the endpoint's listening phase, before the
   //transport server starts serving, so the backlog enters the engine ahead of anything newly arriving and per-pair handling
   //order survives the crash; the handling claim makes any double-enqueue this could ever race into a clean skip.
   //Observation is deliberately not re-dispatched: a recovered tessage was already registered once, and the dedup that
   //shields observers from redeliveries shields them from its re-registration too. A recovered tessage's retries go on from the
   //failed tries and the failing time its row recorded, so a restart neither resets them nor counts the time the endpoint was down.
   async Task ReEnqueueUnHandledTessagesAsync(CancellationToken cancellationToken)
   {
      var unHandled = await _storage.GetUnHandledTessagesAsync(cancellationToken).caf();
      if(unHandled.Count == 0) return;

      this.Log().Info($"Recovery scan: re-enqueueing {unHandled.Count} admitted but unhandled tessage(s) for handling.");
      foreach(var tessage in unHandled)
         _handlerExecutionEngine.Enqueue(AsTransportTessage(tessage), tessage.SenderEndpointId, HandlingFailuresSoFar.RecordedFor(tessage));
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken) =>
      await _storage.GetFailedTessagesAsync(query, cancellationToken).caf();

   //The row and the line change in one turn, so that the tessage is never marked failed while the line holds it. Only the
   //retry that made the row unhandled again enqueues it: a second one finds the line holding it, or the row not marked failed,
   //and does nothing.
   public async Task RetryAsync(TessageId tessageId, CancellationToken cancellationToken) =>
      await _handlerExecutionEngine.RetryInTurnAsync(tessageId, async callerOrStopping =>
      {
         if(await _storage.TryMarkForRetryAsync(tessageId, callerOrStopping).caf() is not {} retried) return;

         this.Log().Info($"Retrying tessage {tessageId}, which was marked failed.");
         _handlerExecutionEngine.EnqueueRetried(AsTransportTessage(retried), retried.SenderEndpointId, HandlingFailuresSoFar.RecordedFor(retried));
      }, cancellationToken).caf();

   TransportTessage.InComing AsTransportTessage(ITessagingSqlLayer.UnHandledTessage tessage) =>
      new(tessage.SerializedTessage, tessage.TypeId.CanonicalString, tessage.TessageId, _typeMap, _serializer);

   public Task ReceiveAsync(IReadOnlyList<TransportTessage.InComing> tessages) => _registrationOfArrivingTessages.RegisterAsync(tessages);

   public void AdmitTommandSentToItself(IAtLeastOnceTommand tommand)
   {
      var (admission, tessage) = BeginAdmitting(tommand);
      AdmissionsOfTheAmbientUnitOfWork().Add(admission, tessage);
   }

   public Task AdmitTommandSentToItselfAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      AdmitTommandSentToItself(tommand);
      return Task.CompletedTask;
   }

   ///<summary>The admissions of the tommands the ambient unit of work sends the endpoint, which it writes as the unit of work<br/>
   /// prepares to commit.</summary>
   AdmissionsOfAUnitOfWork AdmissionsOfTheAmbientUnitOfWork()
   {
      var unitOfWork = Transaction.Current._assert().NotNull();
      var identifier = unitOfWork.TransactionInformation.LocalIdentifier;
      var (admissions, isNew) = _uncommittedUnitsOfWork.Locked(units =>
      {
         if(units.TryGetValue(identifier, out var existing)) return (existing, false);
         var created = new AdmissionsOfAUnitOfWork(this, identifier);
         units.Add(identifier, created);
         return (created, true);
      });
      if(isNew) admissions.EnlistInTheUnitOfWork();
      return admissions;
   }

   ///<summary>Begins admitting <paramref name="tommand"/>, which the endpoint sends itself, in the sender's transaction: its<br/>
   /// admission, ended however that transaction does, and the tommand as the row that admits it holds it.</summary>
   (HandlerExecutionEngine.Coordinator.AdmissionOfATessageSentToItself Admission, TransportTessage.InComing Tessage) BeginAdmitting(IAtLeastOnceTommand tommand)
   {
      var transaction = Transaction.Current._assert().NotNull();
      this.Log().Debug($"Admitting tommand {tommand.Id} ({tommand.GetType().Name}), sent by the endpoint to itself, to be handled once its sender commits");

      //Begun before the row is written, so the admission ends however the sender's transaction does.
      var admission = _handlerExecutionEngine.BeginAdmittingATessageSentToItself(WhatItsAdmissionAdmits(tommand), transaction);

      //The handler gets the tommand as its row holds it, as it would after a restart, never the instance the sender holds.
      return (admission, new TransportTessage.InComing(_serializer.SerializeTessage(tommand), _typeMap.GetId(tommand.GetType()).CanonicalString, tommand.Id, _typeMap, _serializer));
   }

   ///<summary>What the admission of <paramref name="tommand"/> admits, as the endpoint's stop names it while it waits for the<br/>
   /// admission's sender: the tevent that a scheduled publication publishes, or else the tommand.</summary>
   string WhatItsAdmissionAdmits(IAtLeastOnceTommand tommand) =>
      tommand is ScheduledTeventPublication publication
         ? $"the tevent {_typeMap.GetId(publication.TeventTypeId).Type.FullName}, scheduled for later publication"
         : $"the tommand {tommand.GetType().FullName}";

   public Task CloseTommandRunnerAfterJoiningAsync() => _handlerExecutionEngine.CloseTommandRunnerAfterJoiningAsync();

   public Task StopAdmittingTessagesSentToItselfAsync(Action<IReadOnlyList<string>> reportTheUnitsOfWorkItWaitsFor) => _handlerExecutionEngine.StopAdmittingTessagesSentToItselfAsync(reportTheUnitsOfWorkItWaitsFor);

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
