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

///<summary>The engine of a container, in a plain container's composition and in an endpoint's alike: it creates and owns its parts,<br/>
/// the <see cref="AdmissionOfUnitsOfWork"/> and the <see cref="TeventObservationDispatcher"/>, and its container's one lifecycle.<br/>
/// A plain container reaches it as its <see cref="ILocalTessagingEngine"/>; an endpoint gives it its wire, and drives the same<br/>
/// lifecycle through it.</summary>
///<remarks>Its one lifecycle: its one stop, which a call, an endpoint's disposal or the first fatal failure starts, and which<br/>
/// anything after joins; <see cref="Stopped"/>; and the rules for which call reports what the stop failed on. With a wire, an<br/>
/// endpoint's (<see cref="AttachTheWire"/>), the stop takes the wire down around the engine's own phases, and the endpoint's lifecycle<br/>
/// is its engine's.</remarks>
///<remarks>Its own phases of a stop: <see cref="CloseTheAdmissionOfUnitsOfWorkAsync"/>, which refuses every unit of work that would<br/>
/// begin publishing or sending and waits for those it admitted before, then <see cref="DrainTheObserversForGoodAsync"/>. The<br/>
/// observers run in scopes of the engine's container, so the engine must have stopped before the container is disposed: its<br/>
/// <see cref="Dispose"/> refuses otherwise.</remarks>
sealed partial class LocalTessagingEngine : ILocalTessagingEngine, IDisposable
{
   ///<summary>Registers the engine, and its parts as the engine creates them, so that the engine exists whenever one of them does.</summary>
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<TheEngineOfTheContainer>().CreatedBy(() => new TheEngineOfTheContainer()),
                         Singleton.For<LocalTessagingEngine>().CreatedBy((TessageHandlerMap handlerMap, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, FatalFailures fatalFailures, TheEngineOfTheContainer theEngineOfTheContainer, TimeProvider clock)
                                                                            => new LocalTessagingEngine(handlerMap, scopeFactory, backgroundExceptionReporter, tessagesInFlightTracker, taskRunner, fatalFailures, theEngineOfTheContainer, clock)),
                         Singleton.For<AdmissionOfUnitsOfWork>().CreatedBy((LocalTessagingEngine engine) => engine.Admission),
                         Singleton.For<TeventObservationDispatcher>().CreatedBy((LocalTessagingEngine engine) => engine.ObservationDispatcher));

   LocalTessagingEngine(TessageHandlerMap handlerMap, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, FatalFailures fatalFailures, TheEngineOfTheContainer theEngineOfTheContainer, TimeProvider clock)
   {
      _fatalFailures = fatalFailures;
      _clock = clock;
      Admission = new AdmissionOfUnitsOfWork();
      ObservationDispatcher = new TeventObservationDispatcher(handlerMap, scopeFactory, backgroundExceptionReporter, tessagesInFlightTracker, taskRunner, AssertADynamicObserverMissesNothing);
      StoppingOnTheFirstFatalFailure = StopOnTheFirstFatalFailureAsync();
      theEngineOfTheContainer.Created(this);
   }

   ///<summary>Admits the units of work that publish or send through the engine, and refuses them once a stop has begun.</summary>
   internal AdmissionOfUnitsOfWork Admission { get; }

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
      AssertCanBeStoppedFrom(UnitOfWorkId.OfTheAmbientTransaction(), $"{nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}", "the engine");
      await StartOrJoinTheStopAsync(StopStarter.ACallOfStopAsync, cancellationToken).caf();
   }

   public async Task AwaitNoTessagesInFlightAsync(CancellationToken cancellationToken = default)
   {
      await ObservationDispatcher.DrainAsync(cancellationToken: cancellationToken).caf();
      //Once the engine stops on a fatal failure, nothing in flight is no answer: a queue that failed dropped what it had.
      if(_fatalFailures.FirstReported.IsCompleted) await Stopped.caf();
   }

   ///<summary>Asserts that a stop may begin in <paramref name="unitOfWork"/>, the unit of work the call asking for it runs in, if any: not<br/>
   /// in one that has published or sent through the engine, which the stop would wait for, and which can't end before the stop does.<br/>
   /// <paramref name="theCall"/> is what asked for the stop, and <paramref name="whatItStops"/> what it stops, as its failure names them.</summary>
   internal void AssertCanBeStoppedFrom(UnitOfWorkId? unitOfWork, string theCall, string whatItStops) =>
      State.Assert(!Admission.HasAdmitted(unitOfWork),
                   $"{theCall} was called in a unit of work that has published or sent through {whatItStops}, so it could never complete: it waits for every such unit of work to commit or roll back, and this one can't end until the stop has. Call it once the unit of work has ended.");

   ///<summary>Asserts that <paramref name="observer"/>, a dynamic observer about to be created, would observe every tevent it subscribes<br/>
   /// to, wherever those are published. A plain container's engine has every tevent published through it; an endpoint's asks its wire.</summary>
   void AssertADynamicObserverMissesNothing(TeventObserverRegistration observer) => _wire?.AssertADynamicObserverMissesNothingItsPeersPublish(observer);

   ///<summary>The engine's first phase of a stop: refuses every unit of work that would begin publishing or sending from now on, then<br/>
   /// waits, holding no thread, until every unit of work it admitted before has committed or rolled back, but<br/>
   /// <paramref name="theUnitOfWorkTheStopRunsIn"/>, which can end only after the stop has: <see cref="AdmissionOfUnitsOfWork.CloseAsync"/>.</summary>
   Task CloseTheAdmissionOfUnitsOfWorkAsync(Action<IReadOnlyList<string>> reportTheUnitsOfWorkItWaitsFor, UnitOfWorkId? theUnitOfWorkTheStopRunsIn) =>
      Admission.CloseAsync(WhatItsStopStops, reportTheUnitsOfWorkItWaitsFor, theUnitOfWorkTheStopRunsIn);

   ///<summary>The engine's second phase of a stop: waits until every tevent committed has been observed by every observer that observes<br/>
   /// it, then refuses anything more for the observers: <see cref="TeventObservationDispatcher.StopAsync"/>.</summary>
   Task DrainTheObserversForGoodAsync(UnitOfWorkId? theUnitOfWorkTheStopRunsIn) => ObservationDispatcher.StopAsync(WhatItsStopStops, theUnitOfWorkTheStopRunsIn);
}
