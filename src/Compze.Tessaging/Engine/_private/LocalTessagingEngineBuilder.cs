using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageBus._private;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia._private;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Engine._private;

///<summary>The <see cref="ILocalTessagingEngineBuilder"/> of a container's engine: it collects what is declared into the<br/>
/// <see cref="TessageHandlerRegistrations"/> the engine's <see cref="TessageHandlerRoster"/> is built from. A plain container's<br/>
/// composition declares on it directly, and an endpoint's <see cref="Endpoints.EndpointBuilder"/> declares into one.</summary>
sealed class LocalTessagingEngineBuilder : ILocalTessagingEngineBuilder
{
   internal TessageHandlerRegistrations HandlerRegistrations { get; } = new();

   public ILocalTessagingEngineBuilder RegisterTessageBusHandlers(Action<ITessageBusHandlerRegistrar> register)
   {
      HandlerRegistrar.RunCallback<TessageBusHandlerRegistrar>(new(HandlerRegistrations), register);
      return this;
   }

   public ILocalTessagingEngineBuilder RegisterTypermediaHandlers(Action<ITypermediaHandlerRegistrar> register)
   {
      HandlerRegistrar.RunCallback<TypermediaHandlerRegistrar>(new(HandlerRegistrations), register);
      return this;
   }

   public ILocalTessagingEngineBuilder ObserveTevents(Action<ITeventObservationRegistrar> observe)
   {
      HandlerRegistrar.RunCallback<TeventObservationRegistrar>(new(HandlerRegistrations.AddTeventObserver), observe);
      return this;
   }
}
