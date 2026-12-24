using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Endpoints;

///<summary>
/// The base of the two endpoint-declaration tiers (<see cref="ExactlyOnceEndpointDeclaration{TIdentity}"/> /
/// <see cref="BestEffortEndpointDeclaration{TIdentity}"/>). An endpoint-declaration is what an endpoint IS — its identity,
/// its topology stance, and its handlers — declared once, as a class, so that production and tests host the same endpoint
/// by construction. What varies per deployment — transport, serializer, discovery, the actual
/// domain database — is the <see cref="IEndpointEnvironment"/>, passed in when the declaration is built.
///
/// The declaration is a blueprint, not the running endpoint: instantiable and inspectable with no container and no
/// lifecycle, and buildable any number of times — one declaration, several endpoint instances across restarts.
///
/// Declaring is overriding: scalar aspects are value overrides (<see cref="RequiredPeers"/>,
/// <see cref="HandlerAvailabilityTimeout"/>), and each tessage-handler kind has its own registration override — a virtual method receiving
/// the minimal registrar for exactly that kind — so a declaration overrides only the registrations its endpoint actually serves.
/// Wiring the registration overrides do not cover — store integrations, arbitrary component registration — goes through the tier's
/// general <c>Declare</c> override, which receives the full <see cref="EndpointBuilder"/> (the tier's subtype).
///</summary>
///<typeparam name="TIdentity">The endpoint's identity type — the <see cref="IEndpointIdentity"/> whose compiler-enforced<br/>
/// static <see cref="IEndpointIdentity.Name"/> and <see cref="IEndpointIdentity.Id"/> this declaration builds under. Usually<br/>
/// the concrete declaration itself, implementing <see cref="IEndpointIdentity"/> beside inheriting this base; a standalone<br/>
/// identity type works too, for identities that live apart from their declarations, such as in a tapi that processes share.</typeparam>
public abstract class EndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
{
   ///<summary>The endpoint's human-readable name and durable <see cref="EndpointId"/> — the identity every composition shares,<br/>
   /// read from <typeparamref name="TIdentity"/>'s statics.</summary>
   private protected EndpointConfiguration Configuration { get; }

   protected EndpointDeclaration() => Configuration = new EndpointConfiguration(TIdentity.Name, TIdentity.Id);

   ///<summary>The peers this endpoint requires: what it publishes is held for each until it is discovered, but not best-effort tevents<br/>
   /// for one that is in <see cref="UnqueuedPeers"/> too. See <see cref="EndpointBuilder.RequirePeers"/>. Empty by default.</summary>
   protected virtual IReadOnlyList<EndpointId> RequiredPeers => [];

   ///<summary>The peers this endpoint deliberately queues no best-effort tevents for — see<br/>
   /// <see cref="EndpointBuilder.DoNotQueueTeventsFor"/>. An exactly-once endpoint can have a peer here and in <see cref="RequiredPeers"/>.<br/>
   /// Empty by default.</summary>
   protected virtual IReadOnlyList<EndpointId> UnqueuedPeers => [];

   ///<summary>The endpoint's handler-availability timeout — see<br/>
   /// <see cref="EndpointBuilder.SetHandlerAvailabilityTimeout"/>. Null — the default — means the endpoint's<br/>
   /// standard timeout.</summary>
   protected virtual TimeSpan? HandlerAvailabilityTimeout => null;

   ///<summary>Registers the endpoint's components with its container — domain components, query models, and the type-mapping<br/>
   /// requirements of the assemblies they live in (<c>registrar.RequireMappedTypesFromAssemblyContaining&lt;T&gt;()</c>).</summary>
   protected virtual void RegisterComponents(IComponentRegistrar registrar) {}

   ///<summary>Override to register tevent subscriptions that do not demand exactly-once delivery — see <see cref="IBestEffortTeventHandlerRegistrar"/>.</summary>
   protected virtual void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) {}

   ///<summary>Override to register handlers for the navigated tommand kinds whose handler runs in a unit of work — see<br/>
   /// <see cref="ITypermediaTommandHandlerRegistrar"/>.</summary>
   protected virtual void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) {}

   ///<summary>Override to register handlers for <see cref="TessageTypes.INonTransactionalTypermediaTommand"/>s, which run outside any<br/>
   /// unit of work — see <see cref="INonTransactionalTypermediaTommandHandlerRegistrar"/>.</summary>
   protected virtual void RegisterNonTransactionalTypermediaTommandHandlers(INonTransactionalTypermediaTommandHandlerRegistrar handle)
   {
      //review-naming: RegisterNonTransactionalTypermediaTommandHandlers, beside RegisterTypermediaTommandHandlers (Claude, 2026-12-11).
   }

   ///<summary>Override to register tuery handlers — see <see cref="ITueryHandlerRegistrar"/>.</summary>
   protected virtual void RegisterTueryHandlers(ITueryHandlerRegistrar handle) {}

   ///<summary>Override to register tevent observers — observation, the deliberately transaction-ignoring watch surface; see <see cref="ITeventObservationRegistrar"/>.</summary>
   protected virtual void ObserveTevents(ITeventObservationRegistrar observe) {}

   ///<summary>Override to declare observers of the administration tevents the endpoint publishes about itself — see<br/>
   /// <see cref="IAdministrationTeventObservationRegistrar"/>. Unlike <see cref="ObserveTevents"/>, whose observers watch<br/>
   /// committed facts only, an administration tevent may report a unit of work that rolled back.</summary>
   protected virtual void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe)
   {
      //review-naming:administration: ObserveAdministrationTevents, as src/Compze.Tessaging/dev_docs/TODO/tessaging-administration-bus.md names it.
   }

   ///<summary>Declares everything the tiers share onto the builder: the scalar aspects and the shared registration overrides. The tier's own<br/>
   /// <c>Build</c> is the template — environment first, then this, then the tier's own registration overrides, then the general<br/>
   /// <c>Declare</c> override, then the build.</summary>
   private protected void ConfigureSharedAspects(EndpointBuilder builder)
   {
      if(HandlerAvailabilityTimeout is {} timeout) builder.SetHandlerAvailabilityTimeout(timeout);

      builder.RequirePeers([.. RequiredPeers])
             .DoNotQueueTeventsFor([.. UnqueuedPeers])
             .RegisterComponents(RegisterComponents)
             .RegisterTessageBusHandlers(handle => RegisterBestEffortTeventHandlers(handle.BestEffortTevents))
             .RegisterTypermediaHandlers(handle =>
              {
                 RegisterTypermediaTommandHandlers(handle.Tommands);
                 RegisterNonTransactionalTypermediaTommandHandlers(handle.NonTransactionalTommands);
                 RegisterTueryHandlers(handle.Tueries);
              })
             .ObserveTevents(ObserveTevents)
             .ObserveAdministrationTevents(ObserveAdministrationTevents);
   }
}
