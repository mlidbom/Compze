using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Internals.Contracts;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading.Tasks;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.Typermedia;
using Compze.TypeIdentifiers;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tessaging.TessageBus._private;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging.Typermedia._private;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Validation._internal;

namespace Compze.Tessaging.Endpoints;

///<summary>
/// What everything declares on while an endpoint is built: an <see cref="EndpointDeclaration{TIdentity}"/>'s build template
/// runs the <see cref="IEndpointEnvironment"/>'s configuration first, then the declaration's registration overrides, then
/// the tier's general <c>Declare</c> override, which receives this builder whole. An endpoint is an engine given identity
/// and a wire, and this builder declares all three: the engine (<see cref="RegisterTessageBusHandlers"/>,
/// <see cref="RegisterTypermediaHandlers"/>, <see cref="ObserveTevents"/>: the <see cref="ILocalTessagingEngineBuilder"/> a plain
/// container's LocalTessagingEngine is declared through too, so one method that takes it declares an application's handlers
/// for an endpoint or a plain container),
/// the identity (<see cref="Configuration"/>, from the declaration's <see cref="IEndpointIdentity"/>), and the wire: the
/// transport protocol (<see cref="ConfigureTransport"/>), and the topology declarations (<see cref="ParticipateIn{TRegistry}"/> /
/// <see cref="DiscoverEndpointsThrough"/> / <see cref="AnnounceAddressTo"/>, <see cref="RequirePeers"/>,
/// <see cref="DoNotQueueTeventsFor"/>). These choices are parameters, not plugins: the implementation packages offer
/// their choices as extension methods over this builder (e.g. <c>NamedPipeEndpointTransport()</c>), each filling the one
/// parameter it names. The format of what the endpoint sends and receives is no choice: it is Compze's serializer.
///
/// The builder exists only inside the build: the declaration's <c>Build</c> creates it, everything declares on it, the
/// build closes the handler map, and any attempt to declare afterward explodes. Domain components register through <see cref="Registrar"/>,
/// and store integrations (a tevent store's <c>HandleTaggregate</c>, a document db's <c>HandleDocumentType</c>) plug into
/// this same builder — handler contributors like any other.
///
/// Type-id mappings are not declared here: a component declares the assemblies whose type identity it needs where it is
/// registered, through <c>Registrar.RequireMappedTypesFromAssemblyContaining&lt;T&gt;()</c>, and the endpoint's container
/// composes one <see cref="ITypeMap"/> from every such declaration.
///</summary>
public abstract class EndpointBuilder : ILocalTessagingEngineBuilder
{
   //review-naming: ASP.NET Core has a Microsoft.AspNetCore.Builder.EndpointBuilder, which a web project's implicit usings
   //   import, so in such a project this name is ambiguous and the code doesn't compile until it adds a using alias. The Website
   //   project hit it, and the public docs' examples carry the alias. A name of its own, such as TessagingEndpointBuilder, would
   //   avoid it. (website-and-docs, 2026-11-24)

   readonly IContainerBuilder _containerBuilder;
   readonly LocalTessagingEngineBuilder _engine = new();

   readonly List<IEndpointAddressAnnouncer> _addressAnnouncers = [];
   readonly List<EndpointId> _requiredPeers = [];

   ///<summary>The peers declared with <see cref="RequirePeers"/>, once the declaration is complete.</summary>
   private protected IReadOnlySet<EndpointId> RequiredPeerIds => _requiredPeers.ToHashSet();

   readonly BestEffortSubscriptionDeclarations _subscriptionDeclarations;

   ///<summary>Registers local handlers for best-effort tevent delivery from a publisher starting or resuming.</summary>
   public IBestEffortSubscriptionNotifications BestEffortSubscriptionNotifications => _subscriptionDeclarations;

   readonly List<EndpointId> _unqueuedPeers = [];

   ///<summary>The peers declared with <see cref="DoNotQueueTeventsFor"/>, once the declaration is complete.</summary>
   private protected IReadOnlySet<EndpointId> UnqueuedPeerIds => _unqueuedPeers.ToHashSet();

   readonly AdministrationSettings _administration = new();
   readonly List<AdministrationTeventObserver> _administrationTeventObservers = [];
   HandlerAvailabilityTimeout _handlerAvailabilityTimeout = Compze.Tessaging._private.HandlerAvailability.HandlerAvailabilityTimeout.Default;
   bool _handlerAvailabilityTimeoutDeclared;
   Action<IComponentRegistrar>? _registerTransportProtocol;
   ITessagesInFlightTracker? _tessagesInFlightTracker;
   bool _composed;

   private protected EndpointBuilder(IContainerBuilder containerBuilder, EndpointConfiguration configuration)
   {
      _subscriptionDeclarations = new(AssertStillComposing);
      _containerBuilder = containerBuilder;
      Configuration = configuration;
   }

   ///<summary>Registers the endpoint's components with its container — domain components, query models, whatever the endpoint's application code needs.</summary>
   public IComponentRegistrar Registrar => _containerBuilder.Registrar;

   ///<summary>The chainable form of <see cref="Registrar"/>: registers components without breaking out of the declaration<br/>
   /// chain — the same shape as <see cref="ConfigureTransport"/>. This is where an endpoint's<br/>
   /// components declare the type identity they need, through<br/>
   /// <c>RegisterComponents(registrar =&gt; registrar.RequireMappedTypesFromAssemblyContaining&lt;T&gt;())</c>.</summary>
   public EndpointBuilder RegisterComponents(Action<IComponentRegistrar> register)
   {
      AssertStillComposing();
      register(Registrar);
      return this;
   }

   ///<summary>The endpoint's identity and naming; also registered in the container so the endpoint's services can know which endpoint they serve.</summary>
   public EndpointConfiguration Configuration { get; }

   ///<summary>Declares handlers for the TessageBus kinds — tevents and exactly-once tommands — through the<br/>
   /// <see cref="ITessageBusHandlerRegistrar"/>; see <see cref="ILocalTessagingEngineBuilder.RegisterTessageBusHandlers"/>, whose<br/>
   /// declaration idiom this is.</summary>
   public EndpointBuilder RegisterTessageBusHandlers(Action<ITessageBusHandlerRegistrar> register)
   {
      AssertStillComposing();
      _engine.RegisterTessageBusHandlers(register);
      return this;
   }

   ///<summary>Declares handlers for the Typermedia kinds — tueries and navigated tommands, with or without a result — through the<br/>
   /// <see cref="ITypermediaHandlerRegistrar"/>; see <see cref="ILocalTessagingEngineBuilder.RegisterTypermediaHandlers"/>, whose<br/>
   /// declaration idiom this is.</summary>
   public EndpointBuilder RegisterTypermediaHandlers(Action<ITypermediaHandlerRegistrar> register)
   {
      AssertStillComposing();
      _engine.RegisterTypermediaHandlers(register);
      return this;
   }

   ///<summary>Declares composed tevent observers — observation, the deliberately transaction-ignoring watch surface, under its own verb<br/>
   /// so the distinct semantics are visible at the declaration site — see <see cref="ILocalTessagingEngineBuilder.ObserveTevents"/>.</summary>
   public EndpointBuilder ObserveTevents(Action<ITeventObservationRegistrar> registerObservations)
   {
      AssertStillComposing();
      _engine.ObserveTevents(registerObservations);
      return this;
   }

   ILocalTessagingEngineBuilder ILocalTessagingEngineBuilder.RegisterTessageBusHandlers(Action<ITessageBusHandlerRegistrar> register) => RegisterTessageBusHandlers(register);
   ILocalTessagingEngineBuilder ILocalTessagingEngineBuilder.RegisterTypermediaHandlers(Action<ITypermediaHandlerRegistrar> register) => RegisterTypermediaHandlers(register);
   ILocalTessagingEngineBuilder ILocalTessagingEngineBuilder.ObserveTevents(Action<ITeventObservationRegistrar> observe) => ObserveTevents(observe);

   ///<summary>Declares observers of the administration tevents the endpoint publishes about itself, such as a failed attempt to handle a<br/>
   /// tessage: see <see cref="IAdministrationTeventObservationRegistrar"/>. Unlike <see cref="ObserveTevents"/>, whose<br/>
   /// observers watch committed facts only, an administration tevent may report a unit of work that rolled back.</summary>
   public EndpointBuilder ObserveAdministrationTevents(Action<IAdministrationTeventObservationRegistrar> observe)
   {
      //review-naming:administration: ObserveAdministrationTevents, as src/Compze.Tessaging/dev_docs/TODO/tessaging-administration-bus.md names it.
      AssertStillComposing();
      observe(new AdministrationTeventObservationRegistrar(observer =>
      {
         AssertStillComposing();
         _administrationTeventObservers.Add(observer);
      }));
      return this;
   }

   ///<summary>Subscribes this endpoint, from its start, to tevents compatible with <typeparamref name="TTevent"/>, subtypes<br/>
   /// included, for its dynamic observers: those created through <see cref="IDynamicTeventObservers.ObserveTevents"/>, which come<br/>
   /// and go while the endpoint runs. They then observe such tevents wherever they are published, in this endpoint's process or<br/>
   /// another endpoint's. It registers no observer itself.</summary>
   ///<remarks>An endpoint requests the tevent types it subscribes to from its peers, once, when it starts: its handlers' and its<br/>
   /// composed observers' types, and these. A dynamic observer, created later, can't add to that without a round trip to every<br/>
   /// peer, during which tevents would be missed. So in an endpoint, a dynamic observer is rejected unless each of its tevent<br/>
   /// types is compatible with one subscribed here, even when the tevents it wants are only ever published in the endpoint's own<br/>
   /// process: when it is created, nothing can determine that no peer publishes them. It is rejected at once, rather than observing its<br/>
   /// own process's tevents and silently none of the others'. A dynamic observer is then in effect the moment<br/>
   /// <see cref="IDynamicTeventObservers.ObserveTevents"/> returns, with no round trip: one created before a trigger can't miss a<br/>
   /// tevent published right after it. A subscribed tevent that arrives while no dynamic observer observes it is dropped. A plain<br/>
   /// container has no other endpoints, and subscribes nothing for its dynamic observers. An endpoint declaration subscribes in<br/>
   /// its tier's <c>Declare</c> override.</remarks>
   public EndpointBuilder SubscribeForDynamicObservers<TTevent>() where TTevent : ITevent
   {
      AssertStillComposing();
      TessageInspector.AssertValidForSubscription<TTevent>();
      _engine.HandlerRegistrations.SubscribeForDynamicObservers(typeof(TTevent));
      return this;
   }

   //todo: This just taking an IComponentRegistrar feels iffy. Can we make setting up the protocol easier and safer to do?
   ///<summary>Declares the endpoint's transport protocol — the strategy behind the endpoint's one transport server and its<br/>
   /// transport client. Declared exactly once, through a protocol package's named extension<br/>
   /// (<c>NamedPipeEndpointTransport()</c> or <c>TcpEndpointTransport(listenAddress)</c>).</summary>
   public EndpointBuilder ConfigureTransport(Action<IComponentRegistrar> registerTransport)
   {
      AssertStillComposing();
      State.Assert(_registerTransportProtocol is null, () => "The endpoint already declared its transport protocol — an endpoint speaks exactly one.");
      _registerTransportProtocol = registerTransport;
      return this;
   }

   ///<summary>Declares the registry through which this endpoint discovers the endpoints it converses with — the read side of<br/>
   /// discovery, whose write side is <see cref="AnnounceAddressTo"/>. The endpoint's router keeps reconciling its connections<br/>
   /// against the registry's membership. Declaring none means the endpoint discovers nothing: it serves whatever reaches it,<br/>
   /// and its own handler map serves its sends inline (a tommand in the handler map executes in the sender's execution, needing no<br/>
   /// discovery and no wire) — but it connects to no other endpoint.</summary>
   public EndpointBuilder DiscoverEndpointsThrough(IEndpointRegistry registry)
   {
      AssertStillComposing();
      if(ReferenceEquals(EndpointRegistry, registry)) return this; //Idempotent: ParticipateIn and a direct declaration may both name the endpoint's one registry.
      State.Assert(EndpointRegistry is null, () => $"The endpoint already declared the registry it discovers endpoints through — an endpoint discovers through exactly one {nameof(IEndpointRegistry)}.");
      EndpointRegistry = registry;
      return this;
   }

   ///<summary>Declares that the endpoint announces where it listens to <paramref name="announcer"/>. The announcement is made<br/>
   /// in the endpoint's announcing phase — after its listening phase and before its sending phase — so an announced address<br/>
   /// is always one that is actually listening; it is retracted in the mirror phase, before the endpoint's sending stops, so<br/>
   /// the address stops being advertised before anything goes deaf. An endpoint<br/>
   /// announces to every announcer declared; declaring none means the endpoint is found some other way (a fixed address<br/>
   /// list) or only serves.</summary>
   public EndpointBuilder AnnounceAddressTo(IEndpointAddressAnnouncer announcer)
   {
      AssertStillComposing();
      if(!_addressAnnouncers.Contains(announcer)) _addressAnnouncers.Add(announcer); //Idempotent for the same announcer: ParticipateIn and a direct declaration may both name it.
      return this;
   }

   ///<summary>Declares that the endpoint participates in <paramref name="registry"/>: it discovers the other endpoints through<br/>
   /// it (<see cref="DiscoverEndpointsThrough"/>) AND announces its own listening address to it (<see cref="AnnounceAddressTo"/>) —<br/>
   /// the composition a same-machine application suite uses, where every process both finds the others and is found by them.<br/>
   /// Declare the two sides separately instead when a deployment is asymmetric.</summary>
   public EndpointBuilder ParticipateIn<TRegistry>(TRegistry registry) where TRegistry : IEndpointRegistry, IEndpointAddressAnnouncer
   {
      DiscoverEndpointsThrough(registry);
      AnnounceAddressTo(registry);
      return this;
   }

   ///<summary>Declares peers this endpoint requires: peers it works with whose <see cref="EndpointId"/> the composition knows.<br/>
   /// Each time the endpoint starts, every remotable tevent it publishes is held for each required peer until it has discovered that<br/>
   /// peer. Then those that the peer subscribes to are delivered, in order, and the rest are dropped. So nothing that a<br/>
   /// required peer should see is lost to which of the two starts first. Publishing never waits for a required peer.</summary>
   ///<remarks>An <see cref="IExactlyOnceTevent"/> is held in the outbox, stored in the publishing transaction. It stays held when the endpoint<br/>
   /// restarts, and nothing limits how many are: what is held for a peer that never comes grows. Any other tevent is held in<br/>
   /// memory, within the bound of the peer's queue, and is lost when the endpoint's process ends.</remarks>
   ///<remarks>The peer's first advertisement since the endpoint started settles which of the held tevents it gets. From then on, until the<br/>
   /// endpoint restarts, its stored subscriptions decide as each tevent is published, as they do for a peer that isn't required.</remarks>
   ///<remarks>An exactly-once endpoint can also declare a required peer with <see cref="DoNotQueueTeventsFor"/>. Then only the exactly-once<br/>
   /// tevents are held for it, and the others are sent to it only while it is connected. A best-effort endpoint can't declare a peer with<br/>
   /// both: it publishes no exactly-once tevents, so nothing would be held for the peer.</remarks>
   public EndpointBuilder RequirePeers(params EndpointId[] requiredPeers)
   {
      AssertStillComposing();
      State.Assert(!requiredPeers.Contains(Configuration.Id), () => "An endpoint cannot require itself: a peer is another endpoint, and the endpoint's own handler map serves its tessages in-boundary.");
      _requiredPeers.AddRange(requiredPeers);
      return this;
   }

   ///<summary>Declares peers this endpoint deliberately queues no best-effort tevents for — the per-peer opt-down from queue-while-down<br/>
   /// (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>). Ephemerality is a property of the relationship, not of the endpoint:<br/>
   /// an application that requires its billing peer may genuinely not care whether the statistics collector is up. A best-effort tevent for<br/>
   /// a not-queued-for peer is delivered only while the peer is connected: published while it is down, the tevent is dropped,<br/>
   /// and a delivery failure drops the peer's queued stream whole — the subscriber resumes from tevents published after its<br/>
   /// return. Every peer not declared here gets queue-while-down.</summary>
   ///<remarks>An <see cref="IExactlyOnceTevent"/> isn't affected: it waits in the outbox for a peer that is away. So an exactly-once endpoint can<br/>
   /// declare a peer both here and with <see cref="RequirePeers"/>, when the peer must get every exactly-once tevent and reads the<br/>
   /// current state of the rest as it returns. A best-effort endpoint can't: there the two contradict each other.</remarks>
   public EndpointBuilder DoNotQueueTeventsFor(params EndpointId[] peers)
   {
      AssertStillComposing();
      State.Assert(!peers.Contains(Configuration.Id), () => "An endpoint cannot decline queueing for itself: a peer is another endpoint, and the endpoint's own handler map serves its tessages in-boundary.");
      _unqueuedPeers.AddRange(peers);
      return this;
   }

   ///<summary>Declares the endpoint's handler-availability timeout: how long a send whose type has no live, unambiguous<br/>
   /// route right now waits for one to appear — a first contact, a known peer's return, an ambiguity resolving — before<br/>
   /// failing loud. Declared at most once; defaults to a flat 30 seconds<br/>
   /// (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>).</summary>
   public EndpointBuilder SetHandlerAvailabilityTimeout(TimeSpan timeout)
   {
      AssertStillComposing();
      State.Assert(!_handlerAvailabilityTimeoutDeclared, () => "The endpoint already declared its handler-availability timeout — an endpoint has exactly one.");
      _handlerAvailabilityTimeoutDeclared = true;
      _handlerAvailabilityTimeout = new HandlerAvailabilityTimeout(timeout);
      return this;
   }

   internal void SetAdministrationTeventQueueCapacity(int capacity)
   {
      AssertStillComposing();
      Argument.Assert(capacity > 0);
      _administration.TeventQueueCapacity = capacity;
   }

   ///<summary>Supplies the endpoint with the tessages-in-flight tracker its testing composition awaits quiescence through — the<br/>
   /// testing device behind "a test cannot pass with work silently in flight". Production compositions declare none and get<br/>
   /// the do-nothing tracker.</summary>
   internal EndpointBuilder UseTessagesInFlightTracker(ITessagesInFlightTracker tracker)
   {
      AssertStillComposing();
      _tessagesInFlightTracker = tracker;
      return this;
   }

   private protected void AssertStillComposing() =>
      State.Assert(!_composed, () => "The endpoint is already built — its EndpointBuilder exists only inside the declaration's build, and the build closes the handler map.");

   private protected virtual void AssertConfigurationComplete()
   {
      State.Assert(_registerTransportProtocol is not null,
                   () => "The endpoint declares no transport protocol. Declare it in the environment — endpointBuilder.NamedPipeEndpointTransport() or endpointBuilder.TcpEndpointTransport(listenAddress).");
   }

   ///<summary>The registrations both endpoint tiers share: the engine and its application-facing interfaces, identity, discovery serving, the<br/>
   /// transport-speaking substrate (router, known peers and administration, the best-effort delivery leg, request handling),<br/>
   /// Typermedia's serving and navigating sides — both tiers serve all four tessage kinds, unconditionally — and the endpoint's<br/>
   /// administration.</summary>
   void RegisterSharedEndpointCore()
   {
      Registrar.Register(Singleton.For<EndpointId>().Instance(Configuration.Id),
                         Singleton.For<EndpointConfiguration>().Instance(Configuration),
                         Singleton.For<EndpointInstance>().CreatedBy((EndpointConfiguration configuration) => EndpointInstance.Create(configuration.Id)),
                         Singleton.For<AdministrationSettings>().Instance(_administration),
                         Singleton.For<InboxClock>().CreatedBy((TimeProvider clock) => new InboxClock(clock)),
                         Singleton.For<HandlerAvailabilityTimeout>().Instance(_handlerAvailabilityTimeout));

      EndpointInformationQueryExecutor.RegisterWith(Registrar);

      _registerTransportProtocol!(Registrar);
      TessagingSerializer.RegisterWith(Registrar);
      TypermediaSerializer.RegisterWith(Registrar);

      //The engine and its application-facing interfaces — the same core a plain container's LocalTessagingEngine composes.
      Registrar.RegisterLocalTessagingEngineCore(_engine.HandlerRegistrations, _tessagesInFlightTracker ?? new NullOpTessagesInFlightTracker())
               .Register(Singleton.For<TessageHandlerMap>().CreatedBy((TessageHandlerRegistrations registrations, ITypeMap typeMap) => registrations.BuildHandlerMap(typeMap)))
               .UnitOfWorkTeventPublisher()
               .IndependentTeventPublisher()
               .LocalTypermediaNavigatorSession()
               .IndependentLocalTypermediaNavigator();

      //The transport-speaking substrate: one router, the known peers and their public read view, the waiting sends' availability
      //machinery, the best-effort tevent delivery leg (the RequirePeers/DoNotQueueTeventsFor declarations are captured by the
      //lists), and the tier's request handling.
      Registrar.PeerRegistry()
               .KnownPeers()
               .TessagingTransport()
               .HandlerAvailability()
               .BestEffortTeventDelivery(_requiredPeers, _unqueuedPeers, _subscriptionDeclarations)
               .TessagingTransportMessagePoster()
               .BestEffortTessagingRequestHandlers();

      //Typermedia's serving and navigating sides ride the same substrate: typermedia tessages route through the endpoint's
      //one router, and the one advertisement carries the typermedia types beside the TessageBus ones.
      TypermediaHandlerExecutor.RegisterWith(Registrar);
      Registrar.TypermediaTransportServer()
               .TypermediaTransport()
               .TypermediaRouting()
               .RemotableTypermediaNavigator();

      //The endpoint's administration, over the inbox administration the tier registered.
      Registrar.TessagingAdministration([.._administrationTeventObservers]);
   }

   private protected TBuiltEndpoint BuildEndpoint<TBuiltEndpoint>(Func<IDependencyInjectionContainer, TBuiltEndpoint> createEndpoint) where TBuiltEndpoint : Endpoint
   {
      AssertConfigurationComplete();
      //The tier registers first: the shared substrate adapts to what the tier declares - the peer registry's durability
      //follows the tier's declared persistence, so the sql layers must already be registered when it registers.
      RegisterTierComponents();
      RegisterSharedEndpointCore();
      _composed = true;

      var container = _containerBuilder.Build();
      try
      {
         return CreateConfiguredEndpoint(container, createEndpoint);
      }
      catch
      {
         //todo: A retry can encounter resources a consumer's component still holds while this cleanup finishes.
         //   The endpoint itself takes its process lock only at startup.
         _ = DisposeAfterFailedBuildAsync(container);
         throw;
      }
   }

   ///<summary>Preserve the build error while the partial graph finishes releasing. There is no endpoint to dispose later. The engine, if<br/>
   /// the container created it, stops first, as it must before its container is disposed.</summary>
   static async Task DisposeAfterFailedBuildAsync(IDependencyInjectionContainer container)
   {
      var reporter = container.RootResolver.Resolve<IBackgroundExceptionReporter>();
      var cleanup = StopEngineAndDisposeContainerAsync(container);
      await cleanup.caf(ConfigureAwaitOptions.SuppressThrowing);
      if(cleanup.Exception is {} failure) reporter.ReportException(failure.InnerExceptions.Single());
      if(cleanup.IsCanceled) reporter.ReportException(new TaskCanceledException(cleanup));
   }

   static async Task StopEngineAndDisposeContainerAsync(IDependencyInjectionContainer container)
   {
      if(container.RootResolver.Resolve<ContainerEngineAccessor>().EngineOrNull is {} engine)
         await engine.StartOrJoinStopAsync(LocalTessagingEngine.StopTrigger.Disposal, CancellationToken.None).caf(ConfigureAwaitOptions.SuppressThrowing);
      await container.DisposeAsync().caf();
   }

   ///<summary>The endpoint <paramref name="createEndpoint"/> creates in <paramref name="container"/>, once the endpoint's type map, handler map,<br/>
   /// what its handlers depend on and advertisement have proven sound. A composition that fails leaves no endpoint to dispose the container, so its build does.</summary>
   TBuiltEndpoint CreateConfiguredEndpoint<TBuiltEndpoint>(IDependencyInjectionContainer container, Func<IDependencyInjectionContainer, TBuiltEndpoint> createEndpoint) where TBuiltEndpoint : Endpoint
   {
      //Compose the type map here, at composition, so a missing or contradicting type-mapping requirement fails while the
      //composition is still on the stack rather than when the endpoint first serializes something.
      container.RootResolver.Resolve<ITypeMap>();
      var handlerMap = container.RootResolver.Resolve<TessageHandlerMap>();
      handlerMap.AssertContainerSuppliesHandlerDependencies(container);
      //The discovery response includes the endpoint identity and the advertisement from its handler map.
      var advertised = ValidateHandlerMapAndGetAdvertisedTypeIds(handlerMap);
      var discovery = container.RootResolver.Resolve<EndpointInformationQueryExecutor>();
      var handlers = container.RootResolver.Resolve<SubscriptionNotificationHandlers>();
      var advertisement = new EndpointInformation(Configuration.Name, Configuration.Id,
         [..advertised.Select(it => it.CanonicalString)],
         new SubscriptionNotificationSupport(container.RootResolver.Resolve<EndpointInstance>().Id, [..handlers.Publishers]));
      discovery.RegisterQueryHandler<EndpointInformationQuery, EndpointInformation>((_, _, _) => advertisement);
      var deliveringPublisherInstances = container.RootResolver.Resolve<DeliveringPublisherInstances>();
      //A start notice always arrives from another endpoint, over the wire.
      discovery.RegisterQueryHandler<DeliveryStartedOrResumedNotice, SubscriptionAcknowledgement>((notice, _, sender) => deliveringPublisherInstances.Accept(notice, sender._assert().NotNull()));
      discovery.RegisterQueryHandler<SubscriberConfirmationRequest, SubscriptionAcknowledgement>((request, scope, _) => scope.Resolve<BestEffortAttachments>().Confirm(request));

      return createEndpoint(container);
   }

   ///<summary>The tier's own registrations — the exactly-once endpoint's durable vertical; the best-effort endpoint's administration<br/>
   /// of the inbox it doesn't have.</summary>
   private protected virtual void RegisterTierComponents() {}

   ///<summary>The handler map's soundness fails at build, not when the first peer queries: computing the advertisement asserts that<br/>
   /// every advertised type has a type-id mapping and gets a route on the peers' routers. The best-effort tier additionally<br/>
   /// asserts that no registered handler demands more than the endpoint delivers.</summary>
   private protected virtual ISet<TypeId> ValidateHandlerMapAndGetAdvertisedTypeIds(TessageHandlerMap handlerMap) => handlerMap.GetAdvertisedRemoteTessageTypeIds();

   ///<summary>The handler registrations of the endpoint's engine, for the registration surfaces only a tier has.</summary>
   private protected TessageHandlerRegistrations HandlerRegistrations => _engine.HandlerRegistrations;

   private protected IReadOnlyList<IEndpointAddressAnnouncer> AddressAnnouncers => _addressAnnouncers;
   private protected IEndpointRegistry? EndpointRegistry { get; private set; }
}
