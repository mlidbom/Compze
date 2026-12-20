using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Engine;

///<summary>Declares what a LocalTessagingEngine, the tessage-conversing heart of one container, handles and observes: its<br/>
/// handlers of each tessage kind, and its composed tevent observers. A plain container's engine is declared through it, in<br/>
/// <see cref="LocalTessagingEngineRegistrar.LocalTessagingEngine"/>, and so is an endpoint's: <see cref="EndpointBuilder"/><br/>
/// implements it. So one method that takes it declares an application's handlers, unchanged, for either composition.</summary>
///<remarks>Every declaration follows one idiom: a method takes an <see cref="Action{T}"/> over a short-lived registrar and<br/>
/// returns the builder, so declarations chain, and the registrar exists only inside its callback. The callback's end is the<br/>
/// registration's end, the build closes the handler map, and any attempt to register afterward throws. Dynamic observers, which<br/>
/// come and go while the engine runs, are the one exception: they are created through <see cref="IDynamicTeventObservers"/>,<br/>
/// separate from the handler map, which stays closed.</remarks>
///<remarks>Type mappings are not declared here: a component declares the assemblies whose type identity it needs where it is<br/>
/// registered, through <c>Registrar.RequireMappedTypesFromAssemblyContaining&lt;T&gt;()</c>.</remarks>
public interface ILocalTessagingEngineBuilder
{
   //review-naming: ILocalTessagingEngineBuilder, the declaration both builders share: an endpoint's builder builds its engine
   //   too, since an endpoint is an engine given a wire.

   ///<summary>Declares handlers for the TessageBus kinds, tevents and exactly-once tommands, through the<br/>
   /// <see cref="ITessageBusHandlerRegistrar"/>. The tessage's own type carries its guarantee, locality and synchrony.</summary>
   ILocalTessagingEngineBuilder RegisterTessageBusHandlers(Action<ITessageBusHandlerRegistrar> register);

   ///<summary>Declares handlers for the Typermedia kinds, tueries and navigated tommands with or without a result, through the<br/>
   /// <see cref="ITypermediaHandlerRegistrar"/>.</summary>
   ILocalTessagingEngineBuilder RegisterTypermediaHandlers(Action<ITypermediaHandlerRegistrar> register);

   ///<summary>Declares composed tevent observers, which observe for as long as the container lives, through the<br/>
   /// <see cref="ITeventObservationRegistrar"/>. Observation is the watch surface that deliberately ignores transactions,<br/>
   /// under a verb of its own so that its distinct semantics are visible where it is declared. Dynamic observers, which come<br/>
   /// and go while the engine runs, are created through <see cref="IDynamicTeventObservers"/>.</summary>
   ILocalTessagingEngineBuilder ObserveTevents(Action<ITeventObservationRegistrar> observe);
}
