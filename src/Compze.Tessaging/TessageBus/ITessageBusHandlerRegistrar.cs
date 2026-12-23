using Compze.Tessaging.Engine;

namespace Compze.Tessaging.TessageBus;

///<summary>The tommand and tevent handler registrars available inside
/// <see cref="ILocalTessagingEngineBuilder.RegisterTessageBusHandlers"/> and
/// <see cref="Endpoints.EndpointBuilder.RegisterTessageBusHandlers"/>.
/// Matching tevent handlers run in registration order across both tevent registrars.</summary>
public interface ITessageBusHandlerRegistrar
{
   //review-naming: ITessageBusHandlerRegistrar and its ExactlyOnceTommands, ExactlyOnceTevents and BestEffortTevents properties identify the subscription being declared.
   IExactlyOnceTommandHandlerRegistrar ExactlyOnceTommands { get; }
   IExactlyOnceTeventHandlerRegistrar ExactlyOnceTevents { get; }
   IBestEffortTeventHandlerRegistrar BestEffortTevents { get; }

   ///<summary>Lets the engine have handlers and observers, of typermedia too, that take what the container can't supply, for a test<br/>
   /// that composes only the part of an application it tests. Such a handler fails when it runs.</summary>
   internal void AllowMissingDependencies();
}
