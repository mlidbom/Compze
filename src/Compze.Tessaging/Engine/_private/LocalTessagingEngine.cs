using Compze.Internals.UnitOfWork;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading.Tasks;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

///<summary>Owns <see cref="UnitOfWorkAdmission"/> and <see cref="TeventObservationDispatcher"/> for one container.<br/>
/// A plain container exposes the engine as <see cref="ILocalTessagingEngine"/>. An endpoint integrates its lifecycle<br/>
/// through <see cref="AttachEndpointLifecycle"/>.</summary>
///<remarks>The first stop request, endpoint disposal or fatal failure starts a single stop operation.<br/>
/// Subsequent requests join it. <see cref="CloseUnitOfWorkAdmissionAsync"/> rejects new units of work and waits<br/>
/// for admitted ones. <see cref="DrainAndStopObserversAsync"/> completes dispatch before the container is disposed<br/>
/// because observers run in its scopes.</remarks>
sealed partial class LocalTessagingEngine : ILocalTessagingEngine, IDisposable
{
   ///<summary>Registers the engine, and its parts as the engine creates them, so that the engine exists whenever one of them does.</summary>
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<ContainerEngineAccessor>().CreatedBy(() => new ContainerEngineAccessor()),
                         Singleton.For<LocalTessagingEngine>().CreatedBy((TessageHandlerMap handlerMap, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, FatalFailures fatalFailures, ContainerEngineAccessor engineAccessor, TimeProvider clock)
                                                                            => new LocalTessagingEngine(handlerMap, scopeFactory, backgroundExceptionReporter, tessagesInFlightTracker, taskRunner, fatalFailures, engineAccessor, clock)),
                         Singleton.For<UnitOfWorkAdmission>().CreatedBy((LocalTessagingEngine engine) => engine.Admission),
                         Singleton.For<TeventObservationDispatcher>().CreatedBy((LocalTessagingEngine engine) => engine.ObservationDispatcher));

   LocalTessagingEngine(TessageHandlerMap handlerMap, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, FatalFailures fatalFailures, ContainerEngineAccessor engineAccessor, TimeProvider clock)
   {
      _fatalFailures = fatalFailures;
      _clock = clock;
      Admission = new UnitOfWorkAdmission();
      ObservationDispatcher = new TeventObservationDispatcher(handlerMap, scopeFactory, backgroundExceptionReporter, tessagesInFlightTracker, taskRunner, AssertDynamicObserverSubscriptionCovered);
      StopOnFatalFailureTask = StopOnFirstFatalFailureAsync();
      engineAccessor.SetEngine(this);
   }

   ///<summary>Admits the units of work that publish or send through the engine, and rejects new ones when stopping.</summary>
   internal UnitOfWorkAdmission Admission { get; }

   ///<summary>Dispatches committed tevents to their observers: the engine's only background work.</summary>
   internal TeventObservationDispatcher ObservationDispatcher { get; }

   public Task Stopped
   {
      get
      {
         //review-naming: ILocalTessagingEngine.Stopped, as IEndpoint.Stopped, whose own review-naming comment names Completion, as in
         //   TPL Dataflow and channels, as the other candidate (one-lifecycle-for-the-tessaging-engine, 2026-12-09).
         return _stopped.Task;
      }
   }

   public async Task StopAsync(CancellationToken cancellationToken = default)
   {
      AssertStopAllowed(UnitOfWorkId.OfTheAmbientTransaction(), $"{nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}", "the engine");
      await StartOrJoinStopAsync(StopTrigger.ExplicitStop, cancellationToken).caf();
   }

   public async Task AwaitNoTessagesInFlightAsync(CancellationToken cancellationToken = default)
   {
      await ObservationDispatcher.DrainAsync(cancellationToken: cancellationToken).caf();
      //A failed queue may have dropped observations even when no tessages remain in flight.
      if(_fatalFailures.FirstReported.IsCompleted) await Stopped.caf();
   }

   ///<summary>Rejects <paramref name="stopCaller"/> if <paramref name="unitOfWork"/> has published or sent through<br/>
   /// <paramref name="stopTarget"/>. The stop would wait for the caller's own unit of work to finish.</summary>
   internal void AssertStopAllowed(UnitOfWorkId? unitOfWork, string stopCaller, string stopTarget) =>
      State.Assert(!Admission.HasAdmitted(unitOfWork),
                   $"{stopCaller} was called in a unit of work that has published or sent through {stopTarget}, so it could never complete: it waits for every such unit of work to commit or roll back, and this one can't end until the stop has. Call it once the unit of work has ended.");

   ///<summary>Checks that the endpoint subscribed to all tevent types required by <paramref name="observer"/>.<br/>
   /// A plain container receives only local publications and needs no subscription check.</summary>
   void AssertDynamicObserverSubscriptionCovered(TeventObserverRegistration observer) => _endpointLifecycle?.AssertDynamicObserverSubscriptionCovered(observer);

   ///<summary>Closes admission and awaits admitted units of work except <paramref name="stopCallerUnitOfWork"/>.<br/>
   /// <see cref="UnitOfWorkAdmission.CloseAsync"/> reports these to <paramref name="reportPendingUnitsOfWork"/>.</summary>
   Task CloseUnitOfWorkAdmissionAsync(Action<IReadOnlyList<string>> reportPendingUnitsOfWork, UnitOfWorkId? stopCallerUnitOfWork) =>
      Admission.CloseAsync(StopTargetDescription, reportPendingUnitsOfWork, stopCallerUnitOfWork);

   ///<summary>Drains committed observations and closes the dispatcher through <see cref="TeventObservationDispatcher.StopAsync"/>.</summary>
   Task DrainAndStopObserversAsync(UnitOfWorkId? stopCallerUnitOfWork) => ObservationDispatcher.StopAsync(StopTargetDescription, stopCallerUnitOfWork);
}
