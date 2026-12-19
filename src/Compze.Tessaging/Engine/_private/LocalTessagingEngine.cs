using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection._internal;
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
///<remarks>Its one lifecycle: its one stop, which a call, a disposal or the first fatal failure starts, and which anything after<br/>
/// joins; <see cref="Stopped"/>; and the rules for which call reports what the stop failed on. With a wire, an endpoint's<br/>
/// (<see cref="AttachTheWire"/>), the stop takes the wire down around the engine's own phases, and the endpoint's lifecycle is its<br/>
/// engine's.</remarks>
///<remarks>Its own phases of a stop: <see cref="CloseTheAdmissionOfUnitsOfWorkAsync"/>, which refuses every unit of work that would<br/>
/// begin publishing or sending and waits for those it admitted before, then <see cref="DrainTheObserversForGoodAsync"/>. Unless it<br/>
/// has stopped first, the container's asynchronous disposal stops it as its first step, while the container still begins the scopes the<br/>
/// observers run in (<see cref="StopsThatPrecedeDisposal"/>).</remarks>
sealed partial class LocalTessagingEngine : ILocalTessagingEngine, IStopBeforeDisposal, IDisposable
{
   ///<summary>Registers the engine, and its parts as the engine creates them, so that the engine exists whenever one of them does.</summary>
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<LocalTessagingEngine>().CreatedBy((TessageHandlerRoster roster, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, FatalFailures fatalFailures, StopsThatPrecedeDisposal stopsThatPrecedeTheContainersDisposal)
                                                                            => new LocalTessagingEngine(roster, scopeFactory, backgroundExceptionReporter, tessagesInFlightTracker, taskRunner, fatalFailures, stopsThatPrecedeTheContainersDisposal)),
                         Singleton.For<AdmissionOfUnitsOfWork>().CreatedBy((LocalTessagingEngine engine) => engine.Admission),
                         Singleton.For<TeventObservationDispatcher>().CreatedBy((LocalTessagingEngine engine) => engine.ObservationDispatcher));

   LocalTessagingEngine(TessageHandlerRoster roster, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, FatalFailures fatalFailures, StopsThatPrecedeDisposal stopsThatPrecedeTheContainersDisposal)
   {
      _fatalFailures = fatalFailures;
      Admission = new AdmissionOfUnitsOfWork();
      ObservationDispatcher = new TeventObservationDispatcher(roster, scopeFactory, backgroundExceptionReporter, tessagesInFlightTracker, taskRunner, AssertADynamicObserverMissesNothing);
      stopsThatPrecedeTheContainersDisposal.Add(this);
      StoppingOnTheFirstFatalFailure = StopOnTheFirstFatalFailureAsync();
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

   ///<summary>The engine's stop, which the container runs as the first step of its disposal, while it still begins the scopes the<br/>
   /// observers run in: it starts the stop, unless it has begun, and awaits it.</summary>
   ///<remarks>A container disposed in a unit of work of its own, as when its owner disposes it while that work still runs, can't<br/>
   /// wait for that unit of work, which ends only after the disposal: a stop the disposal starts waits for every other. If that unit<br/>
   /// of work has published through the engine, it rolls back at its commit.</remarks>
   ///<remarks>An endpoint stops itself before it disposes its container, and its disposal reports what the stop failed on. In a plain<br/>
   /// container, this throws what only a disposal reports: all the stop failed on when the disposal started it, else what the stop<br/>
   /// failed on after <see cref="Stopped"/> reported a fatal failure, and the fatal failures reported after the stop. A stop still<br/>
   /// waiting after its final join throws its <see cref="TimeoutException"/>, and the container disposes its components all the same.</remarks>
   ///<remarks>The stop of a hand-over disposes its endpoint's container itself, once it has stopped the engine, and waits for that<br/>
   /// disposal before it ends: so this doesn't wait for that stop, which would wait for itself.</remarks>
   public async Task StopForTheContainersDisposalAsync()
   {
      if(_stopping?.StartedBy == StopStarter.AHandOver) return;
      var stopping = StartOrJoinTheStopAsync(StopStarter.Disposal, CancellationToken.None);
      await stopping.caf(ConfigureAwaitOptions.SuppressThrowing);
      if(_wire != null) return;
      if(!StoppingFinished.IsCompleted)
      {
         await stopping.caf();
         return;
      }

      ReportFailuresLeftForDisposal();
   }

   public void AssertStopped()
   {
      if(!StoppingFinished.IsCompleted)
         throw new InvalidOperationException($"{WhatItsStopStops} has not stopped. Await {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)} before synchronous disposal, or use {nameof(IAsyncDisposable.DisposeAsync)}. Nothing has been disposed.");
   }

   public void ReportFailuresLeftForDisposal()
   {
      if(_wire != null) return;
      var failures = new FailureGatherer();
      failures.Add(WhatOnlyDisposalReportsOfTheStop());
      failures.Add(FatalFailuresTheStopDidNotSurface);
      failures.ThrowIfAny($"{WhatItsStopStops} was stopped by its container's disposal with several failures.");
   }
}
