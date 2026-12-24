using Compze.Tessaging.Engine._private;
using Compze.Tessaging.Validation._internal;
using Compze.Internals.Contracts;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>Collects handler and observer registrations while the engine is being composed.<br/>
/// <see cref="BuildHandlerMap"/> closes registration and builds the immutable <see cref="TessageHandlerMap"/>.</summary>
///<remarks>Registration rejects a second handler for the same tuery or tommand type immediately.<br/>
/// A tevent type can have multiple subscriptions.</remarks>
sealed class TessageHandlerRegistrations
{
   readonly IMonitor _monitor = IMonitor.New();
   bool _isHandlerMapBuilt;
   bool _allowsMissingDependencies;

   readonly List<TeventHandlerRegistration> _teventHandlers = [];
   readonly List<TeventObserverRegistration> _teventObservers = [];
   readonly Dictionary<Type, NonTransactionalTommandRegistration> _nonTransactionalTommands = [];
   readonly Dictionary<Type, VoidTommandHandlerRegistration> _voidTommandHandlers = new();
   readonly Dictionary<Type, TessageHandlerMap.TommandHandlerWithResult<IUnitOfWorkResolver>> _tommandHandlersWithResults = new();
   readonly Dictionary<Type, TessageHandler<ITommand, IScopeResolver>> _nonTransactionalTypermediaVoidTommandHandlers = new();
   readonly Dictionary<Type, TessageHandlerMap.TommandHandlerWithResult<IScopeResolver>> _nonTransactionalTypermediaTommandHandlersWithResults = new();
   readonly Dictionary<Type, TessageHandlerWithResult<ITuery, IScopeResolver, object>> _tueryHandlers = new();
   readonly List<Type> _subscribedTeventTypes = [];
   readonly List<Type> _dynamicObserverSubscriptionTypes = [];


   ///<summary>Registers a participation handler for tevents compatible with <typeparamref name="TTevent"/>: see<br/>
   /// <see cref="TeventHandlerRegistration"/>. A tevent runs its handlers in the order they were registered, whatever types they<br/>
   /// subscribe to.</summary>
   internal void AddTeventHandler<TTevent>(TessageHandler<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTevent : ITevent => _monitor.Locked(() =>
   {
      AssertRegistrationOpen();
      _teventHandlers.Add(TeventHandlerRegistration.Create(handler, InboxHandlingChoices.Create(order, transactionTimeout)));
      _subscribedTeventTypes.Add(typeof(TTevent));
   });

   ///<summary>Registers <paramref name="observer"/> — observation, the deliberately transaction-ignoring watch surface: committed<br/>
   /// facts only, dispatched off-thread by the engine's <see cref="TeventObservationDispatcher"/>, never by the transactional<br/>
   /// pipelines. The subscribed type joins the advertised set exactly as a participation subscription does: an observation-only<br/>
   /// subscription must still pull the tevent across the wire.</summary>
   internal void AddTeventObserver(TeventObserverRegistration observer) => _monitor.Locked(() =>
   {
      AssertRegistrationOpen();
      _teventObservers.Add(observer);
      _subscribedTeventTypes.Add(observer.SubscribedTeventType);
   });

   ///<summary>Subscribes the endpoint to tevents compatible with <paramref name="teventType"/> for its dynamic observers:<br/>
   /// <see cref="Endpoints.EndpointBuilder.SubscribeForDynamicObservers{TTevent}"/>. The type joins the advertised set exactly as<br/>
   /// a composed observer's subscription does, so the endpoint's peers send it such tevents from the start, and a dynamic<br/>
   /// observer of them is in effect the moment it is created.</summary>
   internal void SubscribeForDynamicObservers(Type teventType) => _monitor.Locked(() =>
   {
      AssertRegistrationOpen();
      _dynamicObserverSubscriptionTypes.Add(teventType);
      _subscribedTeventTypes.Add(teventType);
   });

   ///<summary>Registers the handler for <typeparamref name="TTommand"/> — a tommand whose type declares no result. The handler<br/>
   /// receives the <see cref="IUnitOfWorkResolver"/> of the unit of work its execution IS: a tommand mutates state, so every path<br/>
   /// that executes one runs it inside a unit of work, and its effects commit or roll back as a whole.</summary>
   internal void AddVoidTommandHandler<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTommand : ITommand =>
      _monitor.Locked(() => RegisterVoidTommandHandler(handler, isDeferred: false, InboxHandlingChoices.Create(order, transactionTimeout)));

   ///<summary>Registers the deferred handler for <typeparamref name="TTommand"/>: one that never runs in its sender's unit of<br/>
   /// work, since the endpoint's inbox runs it in one of its own once the sender has committed — see<br/>
   /// <see cref="TessageBus.IDeferredTommandHandlerRegistrar"/>. A tommand type has one handler, deferred or not.</summary>
   internal void AddDeferredTommandHandler<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand =>
      _monitor.Locked(() => RegisterVoidTommandHandler(handler, isDeferred: true, InboxHandlingChoices.Create(order, transactionTimeout)));

   internal void AddNonTransactionalTommandHandler<TTommand>(NonTransactionalTommandRegistration handler) where TTommand : IAtLeastOnceTommand =>
      _monitor.Locked(() =>
      {
         AssertRegistrationOpen();
         TessageInspector.AssertValid<TTommand>();
         AssertSingleHandlerKindIsUnregistered(_voidTommandHandlers, typeof(TTommand));
         AssertSingleHandlerKindIsUnregistered(_nonTransactionalTommands, typeof(TTommand));
         _nonTransactionalTommands.Add(typeof(TTommand), handler);
      });

   void RegisterVoidTommandHandler<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler, bool isDeferred, InboxHandlingChoices inboxHandling) where TTommand : ITommand
   {
      AssertRegistrationOpen();
      TessageInspector.AssertValid<TTommand>();
      State.Assert(!typeof(TTommand).Implements(typeof(ITommand<>)),
                   $"{typeof(TTommand)} expects a result. You must register a handler that returns its result.");
      AssertSingleHandlerKindIsUnregistered(_voidTommandHandlers, typeof(TTommand));

      AssertSingleHandlerKindIsUnregistered(_nonTransactionalTommands, typeof(TTommand));
      _voidTommandHandlers.Add(typeof(TTommand),
                               new VoidTommandHandlerRegistration(handler.Adapt<ITommand>(tommand => (TTommand)tommand), isDeferred, inboxHandling));
   }

   ///<summary>Registers the handler for <typeparamref name="TTommand"/>, which returns a result — see <see cref="AddVoidTommandHandler{TTommand}"/>.</summary>
   internal void AddTommandHandlerWithResult<TTommand, TResult>(TessageHandlerWithResult<TTommand, IUnitOfWorkResolver, TResult> handler) where TTommand : ITommand<TResult> where TResult : class => _monitor.Locked(() =>
   {
      AssertRegistrationOpen();
      TessageInspector.AssertValid<TTommand>();
      AssertSingleHandlerKindIsUnregistered(_tommandHandlersWithResults, typeof(TTommand));

      _tommandHandlersWithResults.Add(typeof(TTommand),
                                      new TessageHandlerMap.TommandHandlerWithResult<IUnitOfWorkResolver>(typeof(TResult), handler.Adapt<ITommand, object>(tommand => (TTommand)tommand, (tommand, result) => TessageValidator.RequireResult(tommand, result))));
   });

   ///<summary>Registers the handler for <typeparamref name="TTommand"/>, a non-transactional typermedia tommand whose type declares no<br/>
   /// result: it receives a plain <see cref="IScopeResolver"/>, since it runs outside any unit of work, as a tuery's handler does.</summary>
   internal void AddNonTransactionalTypermediaVoidTommandHandler<TTommand>(TessageHandler<TTommand, IScopeResolver> handler) where TTommand : INonTransactionalTypermediaTommand => _monitor.Locked(() =>
   {
      AssertRegistrationOpen();
      TessageInspector.AssertValid<TTommand>();
      AssertNonTransactionalHandlingAllowed<TTommand>();
      State.Assert(!typeof(TTommand).Implements(typeof(ITommand<>)),
                   $"{typeof(TTommand)} expects a result. You must register a handler that returns its result.");
      AssertSingleHandlerKindIsUnregistered(_nonTransactionalTypermediaVoidTommandHandlers, typeof(TTommand));

      _nonTransactionalTypermediaVoidTommandHandlers.Add(typeof(TTommand), handler.Adapt<ITommand>(tommand => (TTommand)tommand));
   });

   ///<summary>Registers the handler for <typeparamref name="TTommand"/>, a non-transactional typermedia tommand that returns<br/>
   /// a result — see <see cref="AddNonTransactionalTypermediaVoidTommandHandler{TTommand}"/>.</summary>
   internal void AddNonTransactionalTypermediaTommandHandlerWithResult<TTommand, TResult>(TessageHandlerWithResult<TTommand, IScopeResolver, TResult> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class => _monitor.Locked(() =>
   {
      AssertRegistrationOpen();
      TessageInspector.AssertValid<TTommand>();
      AssertNonTransactionalHandlingAllowed<TTommand>();
      AssertSingleHandlerKindIsUnregistered(_nonTransactionalTypermediaTommandHandlersWithResults, typeof(TTommand));

      _nonTransactionalTypermediaTommandHandlersWithResults.Add(typeof(TTommand),
                                                                new TessageHandlerMap.TommandHandlerWithResult<IScopeResolver>(typeof(TResult), handler.Adapt<ITommand, object>(tommand => (TTommand)tommand, (tommand, result) => TessageValidator.RequireResult(tommand, result))));
   });

   static void AssertNonTransactionalHandlingAllowed<TTommand>() =>
      State.Assert(!typeof(TTommand).Is<IMustBeHandledTransactionally>(),
                   $"{typeof(TTommand).FullName} must be handled transactionally ({nameof(IMustBeHandledTransactionally)}), so a handler that runs outside any unit of work can't serve it.");

   ///<summary>Registers the handler for <typeparamref name="TTuery"/>. Tuery handlers receive a plain <see cref="IScopeResolver"/>,<br/>
   /// deliberately: a tuery changes nothing, so its execution is a scope, not a unit of work — no transaction is demanded, and<br/>
   /// when the caller has one the reads simply join its consistency.</summary>
   internal void AddTueryHandler<TTuery, TResult>(TessageHandlerWithResult<TTuery, IScopeResolver, TResult> handler) where TTuery : ITuery<TResult> where TResult : class => _monitor.Locked(() =>
   {
      AssertRegistrationOpen();
      TessageInspector.AssertValid<TTuery>();
      AssertSingleHandlerKindIsUnregistered(_tueryHandlers, typeof(TTuery));

      _tueryHandlers.Add(typeof(TTuery), handler.Adapt<ITuery, object>(tuery => (TTuery)tuery, (tuery, result) => TessageValidator.RequireResult(tuery, result)));
   });

   ///<summary>Makes <see cref="TessageHandlerMap.AssertContainerSuppliesHandlerDependencies"/> accept handlers whose dependencies the<br/>
   /// container can't supply. Such a handler fails when it runs.</summary>
   internal void AllowMissingDependencies() => _monitor.Locked(() =>
   {
      AssertRegistrationOpen();
      _allowsMissingDependencies = true;
   });

   ///<summary>Builds the immutable <see cref="TessageHandlerMap"/> and closes registration.<br/>
   /// Each container built from the same composition builds its own handler map from the same registrations.</summary>
   internal TessageHandlerMap BuildHandlerMap(ITypeMap typeMap) => _monitor.Locked(() =>
   {
      _isHandlerMapBuilt = true;
      return new TessageHandlerMap(teventHandlers: [.._teventHandlers],
                                      teventObservers: [.._teventObservers],
                                      dynamicObserverSubscriptionTypes: [.._dynamicObserverSubscriptionTypes],
                                      nonTransactionalTommands: new Dictionary<Type, NonTransactionalTommandRegistration>(_nonTransactionalTommands),
                                      voidTommandHandlers: new Dictionary<Type, VoidTommandHandlerRegistration>(_voidTommandHandlers),
                                      tommandHandlersWithResults: new Dictionary<Type, TessageHandlerMap.TommandHandlerWithResult<IUnitOfWorkResolver>>(_tommandHandlersWithResults),
                                      nonTransactionalTypermediaVoidTommandHandlers: new Dictionary<Type, TessageHandler<ITommand, IScopeResolver>>(_nonTransactionalTypermediaVoidTommandHandlers),
                                      nonTransactionalTypermediaTommandHandlersWithResults: new Dictionary<Type, TessageHandlerMap.TommandHandlerWithResult<IScopeResolver>>(_nonTransactionalTypermediaTommandHandlersWithResults),
                                      tueryHandlers: new Dictionary<Type, TessageHandlerWithResult<ITuery, IScopeResolver, object>>(_tueryHandlers),
                                      subscribedTeventTypes: [.._subscribedTeventTypes],
                                      allowsMissingDependencies: _allowsMissingDependencies,
                                      typeMap: typeMap);
   });

   void AssertRegistrationOpen() =>
      State.Assert(!_isHandlerMapBuilt,
                   () => $"The {nameof(TessageHandlerMap)} is already built. Register all handlers before building the container.");

   static void AssertSingleHandlerKindIsUnregistered<THandler>(Dictionary<Type, THandler> handlers, Type tessageType) =>
      State.Assert(!handlers.ContainsKey(tessageType),
                   $"A handler for {tessageType.FullName} is already registered. Tueries and tommands are single-handler tessages. The handler map allows only one registration per type.");
}
