using Compze.Tessaging.Engine.Wiring;
using Compze.DependencyInjection;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._private;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tessaging.Engine._private;

///<summary>Registers the engine's core into a container: the gathered <see cref="TessageHandlerRegistrations"/>, the<br/>
/// <see cref="TessageHandlerRoster"/> built from them when the container's singletons materialize, the one<br/>
/// <see cref="TessageHandlerExecutor"/>, the <see cref="LocalTessagingEngine"/> with the parts it creates — its<br/>
/// <see cref="AdmissionOfUnitsOfWork"/> and its <see cref="TeventObservationDispatcher"/>, the engine's only background machinery —<br/>
/// the <see cref="IDynamicTeventObservers"/> that creates dynamic observers, the <see cref="ITessagesInFlightTracker"/> the engine<br/>
/// reports its observation bookkeeping to, and the task runner and background-exception reporter it dispatches through. The one<br/>
/// wiring home both the plain-container composition (<see cref="LocalTessagingEngineRegistrar.LocalTessagingEngine"/>) and the<br/>
/// endpoint compositions (<c>EndpointBuilder</c> in Compze.Tessaging.Endpoints) compose.</summary>
static class LocalTessagingEngineCoreRegistrar
{
   ///<summary>Registers the engine's core from <paramref name="handlerRegistrations"/>, with <paramref name="tessagesInFlightTracker"/> tracking<br/>
   /// the tessages in flight: an endpoint's testing host's tracker, or the null device when nothing tracks, as in a plain container,<br/>
   /// which no testing host awaits.</summary>
   internal static IComponentRegistrar RegisterLocalTessagingEngineCore(this IComponentRegistrar registrar, TessageHandlerRegistrations handlerRegistrations, ITessagesInFlightTracker tessagesInFlightTracker)
   {
      //The roster is built over the tessage type hierarchy, and the tessages it routes carry entity ids in their payloads.
      return registrar
            .RegisterTypeMap()
            .Register(Singleton.For<TessageHandlerRegistrations>().Instance(handlerRegistrations),
                      Singleton.For<TessageHandlerRoster>().CreatedBy((TessageHandlerRegistrations registrations, ITypeMap typeMap) => registrations.BuildRoster(typeMap)),
                      Singleton.For<TessageHandlerExecutor>().CreatedBy((TessageHandlerRoster roster, IScopeFactory scopeFactory) => new TessageHandlerExecutor(roster, scopeFactory)),
                      Singleton.For<ITessagesInFlightTracker>().Instance(tessagesInFlightTracker),
                      Singleton.For<IDynamicTeventObservers>().CreatedBy((TeventObservationDispatcher observationDispatcher) => new DynamicTeventObservers(observationDispatcher)))
            .Register(LocalTessagingEngine.RegisterWith)
            .TaskRunner()
            .Register(FatalFailures.RegisterWith)
            .BackgroundExceptionReporter();
   }
}
