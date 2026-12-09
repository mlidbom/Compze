using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Threading;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Engine._private;

///<summary>The engine of a container, in a plain container's composition and in an endpoint's alike: it creates and owns its parts,<br/>
/// the <see cref="AdmissionOfUnitsOfWork"/> and the <see cref="TeventObservationDispatcher"/>, and runs its own phases of a stop.<br/>
/// A plain container reaches it as its <see cref="ILocalTessagingEngine"/>; an endpoint's stop runs its phases after taking the<br/>
/// endpoint's wire down.</summary>
///<remarks>Its one lifecycle: its one stop, which a call, a disposal or, with a wire, the first fatal failure starts, and which<br/>
/// anything after joins; <see cref="Stopped"/>; and the rules for which call reports what the stop failed on. With a wire, an<br/>
/// endpoint's (<see cref="AttachTheWire"/>), the stop takes the wire down around the engine's own phases, and the endpoint's<br/>
/// lifecycle is its engine's.</remarks>
///<remarks>Its own phases of a stop: <see cref="CloseTheAdmissionOfUnitsOfWorkAsync"/>, which refuses every unit of work that would<br/>
/// begin publishing or sending and waits for those it admitted before, then <see cref="DrainTheObserversForGoodAsync"/>. Unless it<br/>
/// has stopped first, the container's disposal runs both as its first step, while the container still begins the scopes the<br/>
/// observers run in (<see cref="StopsThatPrecedeDisposal"/>).</remarks>
sealed partial class LocalTessagingEngine : ILocalTessagingEngine, IDisposable
{
   ///<summary>Registers the engine, and its parts as the engine creates them, so that the engine exists whenever one of them does.</summary>
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<LocalTessagingEngine>().CreatedBy((TessageHandlerRoster roster, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, FatalFailures fatalFailures, StopsThatPrecedeDisposal stopsThatPrecedeTheContainersDisposal)
                                                                            => new LocalTessagingEngine(roster, scopeFactory, backgroundExceptionReporter, tessagesInFlightTracker, taskRunner, fatalFailures, stopsThatPrecedeTheContainersDisposal)),
                         Singleton.For<AdmissionOfUnitsOfWork>().CreatedBy((LocalTessagingEngine engine) => engine.Admission),
                         Singleton.For<TeventObservationDispatcher>().CreatedBy((LocalTessagingEngine engine) => engine.ObservationDispatcher));

   const string WhatTheStopOfAPlainContainerStops = $"The LocalTessagingEngine of the container ({nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)})";
   const string WhatTheContainersDisposalStops = "The Tessaging engine of the container, which the container's disposal stopped";

   ///<summary>How long a plain container's stop waits for each observer's queue to empty.</summary>
   static readonly WaitTimeout PatienceWithEachObserverQueue = TeventObservationDispatcher.PatienceWithEachObserverQueue;

   LocalTessagingEngine(TessageHandlerRoster roster, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, FatalFailures fatalFailures, StopsThatPrecedeDisposal stopsThatPrecedeTheContainersDisposal)
   {
      _fatalFailures = fatalFailures;
      Admission = new AdmissionOfUnitsOfWork();
      ObservationDispatcher = new TeventObservationDispatcher(roster, scopeFactory, backgroundExceptionReporter, tessagesInFlightTracker, taskRunner);
      stopsThatPrecedeTheContainersDisposal.Add(StopUnlessItHasStoppedAsync);
   }

   ///<summary>Admits the units of work that publish or send through the engine, and refuses them once a stop has begun.</summary>
   internal AdmissionOfUnitsOfWork Admission { get; }

   ///<summary>Dispatches committed tevents to their observers: the engine's only background work.</summary>
   internal TeventObservationDispatcher ObservationDispatcher { get; }

   public async Task StopAsync(CancellationToken cancellationToken = default)
   {
      AssertCanBeStoppedFrom(UnitOfWorkId.OfTheAmbientTransaction(), $"{nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}", "the engine");
      var stopped = false;
      try
      {
         await CloseTheAdmissionOfUnitsOfWorkAsync(WhatTheStopOfAPlainContainerStops, static _ => {}, cancellationToken).caf();
         await DrainTheObserversForGoodAsync(WhatTheStopOfAPlainContainerStops, PatienceWithEachObserverQueue, cancellationToken).caf();
         stopped = true;
      }
      finally
      {
         //A stop that is cancelled, or gives up on an observer queue that won't drain, leaves the engine running.
         if(!stopped) Admission.ReopenAfterAStopThatDidNotComplete();
      }
   }

   public async Task AwaitNoTessagesInFlightAsync(CancellationToken cancellationToken = default) => await ObservationDispatcher.DrainAsync(cancellationToken: cancellationToken).caf();

   ///<summary>Asserts that a stop may begin in <paramref name="unitOfWork"/>, the unit of work the call asking for it runs in, if any: not<br/>
   /// in one that has published or sent through the engine, which the stop would wait for, and which can't end before the stop does.<br/>
   /// <paramref name="theCall"/> is what asked for the stop, and <paramref name="whatItStops"/> what it stops, as its failure names them.</summary>
   internal void AssertCanBeStoppedFrom(UnitOfWorkId? unitOfWork, string theCall, string whatItStops) =>
      State.Assert(!Admission.HasAdmitted(unitOfWork),
                   () => $"{theCall} was called in a unit of work that has published or sent through {whatItStops}, so it could never complete: it waits for every such unit of work to commit or roll back, and this one can't end until the stop has. Stop it once the unit of work has ended.");

   ///<summary>The engine's first phase of a stop of <paramref name="whatStops"/>: refuses every unit of work that would begin publishing or<br/>
   /// sending from now on, then waits, holding no thread, until every unit of work it admitted before has committed or rolled back, but<br/>
   /// <paramref name="theUnitOfWorkTheStopRunsIn"/>, which can end only after the stop has: <see cref="AdmissionOfUnitsOfWork.CloseAsync"/>.</summary>
   internal Task CloseTheAdmissionOfUnitsOfWorkAsync(string whatStops, Action<IReadOnlyList<string>> reportTheUnitsOfWorkItWaitsFor, CancellationToken cancellationToken, UnitOfWorkId? theUnitOfWorkTheStopRunsIn = null) =>
      Admission.CloseAsync(whatStops, reportTheUnitsOfWorkItWaitsFor, cancellationToken, theUnitOfWorkTheStopRunsIn);

   ///<summary>The engine's second phase of a stop of <paramref name="whatStops"/>: waits until every tevent committed has been observed by<br/>
   /// every observer that observes it, waiting at most <paramref name="patience"/> for each observer's queue, then refuses anything<br/>
   /// more for the observers: <see cref="TeventObservationDispatcher.StopAsync"/>.</summary>
   internal Task DrainTheObserversForGoodAsync(string whatStops, WaitTimeout patience, CancellationToken cancellationToken, UnitOfWorkId? theUnitOfWorkTheStopRunsIn = null) =>
      ObservationDispatcher.StopAsync(whatStops, patience, cancellationToken, theUnitOfWorkTheStopRunsIn);

   ///<summary>The engine's stop, which the container runs as the first step of its disposal, while it still begins the scopes the<br/>
   /// observers run in: for a container disposed without <see cref="ILocalTessagingEngine.StopAsync"/>, or an endpoint whose stop<br/>
   /// didn't complete, it does what that stop does. Once the engine has stopped, it does nothing.</summary>
   ///<remarks>A container disposed in a unit of work of its own, as when its owner disposes it while that work still runs, can't<br/>
   /// wait for that unit of work, which ends only after the disposal: the stop waits for every other. The unit of work then commits<br/>
   /// or rolls back after the container is disposed. If it commits, the commit throws afterwards, since no observer can observe its<br/>
   /// tevents any more.</remarks>
   async Task StopUnlessItHasStoppedAsync()
   {
      if(ObservationDispatcher.HasStopped) return;
      var theUnitOfWorkTheDisposalRunsIn = UnitOfWorkId.OfTheAmbientTransaction();
      await CloseTheAdmissionOfUnitsOfWorkAsync(WhatTheContainersDisposalStops, static _ => {}, CancellationToken.None, theUnitOfWorkTheDisposalRunsIn).caf();
      await DrainTheObserversForGoodAsync(WhatTheContainersDisposalStops, PatienceWithEachObserverQueue, CancellationToken.None, theUnitOfWorkTheDisposalRunsIn).caf();
   }
}
