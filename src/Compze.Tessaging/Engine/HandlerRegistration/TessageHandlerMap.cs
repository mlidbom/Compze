using Compze.Tessaging.Engine._private;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Internals.Contracts;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Engine.Exceptions;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine.HandlerRegistration;

///<summary>The closed set of what one engine understands: an immutable map from tessage type to handler covering all four<br/>
/// tessage kinds — tevents and tommands of the TessageBus style, tueries and tommands of the Typermedia style — plus tevent<br/>
/// observation. Produced from the composition's gathered <see cref="TessageHandlerRegistrations"/> when the engine is built and<br/>
/// never modified afterward: the handler map can only change by building a new engine, which is what a process restart does.</summary>
///<remarks>Tevent handlers are multi-subscriber: a published tevent reaches every handler whose subscribed type it is compatible<br/>
/// with, through the type hierarchy. Tueries and tommands have exactly one handler each — a missing one is the<br/>
/// <see cref="NoHandlerException"/> on every lookup path, never a raw dictionary failure. The handler map is also the single source<br/>
/// of truth for the engine's advertisement (<see cref="GetAdvertisedRemoteTessageTypeIds"/>): the remotable types it serves, as<br/>
/// canonical type-ids, computed once.</remarks>
public class TessageHandlerMap
{
   readonly IReadOnlyList<TeventHandlerRegistration> _teventHandlers;
   readonly IReadOnlyDictionary<Type, NonTransactionalTommandRegistration> _nonTransactionalTommands;
   readonly IReadOnlyDictionary<Type, VoidTommandHandlerRegistration> _voidTommandHandlers;
   readonly IReadOnlyDictionary<Type, TommandHandlerWithResult<IUnitOfWorkResolver>> _tommandHandlersWithResults;
   readonly IReadOnlyDictionary<Type, TessageHandler<ITommand, IScopeResolver>> _nonTransactionalTypermediaVoidTommandHandlers;
   readonly IReadOnlyDictionary<Type, TommandHandlerWithResult<IScopeResolver>> _nonTransactionalTypermediaTommandHandlersWithResults;
   readonly IReadOnlyDictionary<Type, TessageHandlerWithResult<ITuery, IScopeResolver, object>> _tueryHandlers;
   readonly IReadOnlyList<Type> _subscribedTeventTypes;
   readonly bool _allowsMissingDependencies;
   readonly ITypeMap _typeMap;

   readonly Lazy<ISet<TypeId>> _handledRemoteTessageBusTypeIds;
   readonly Lazy<ISet<TypeId>> _handledRemoteTypermediaTypeIds;

   internal TessageHandlerMap(IReadOnlyList<TeventHandlerRegistration> teventHandlers,
                                 IReadOnlyList<TeventObserverRegistration> teventObservers,
                                 IReadOnlyList<Type> dynamicObserverSubscriptionTypes,
                                 IReadOnlyDictionary<Type, NonTransactionalTommandRegistration> nonTransactionalTommands,
                                 IReadOnlyDictionary<Type, VoidTommandHandlerRegistration> voidTommandHandlers,
                                 IReadOnlyDictionary<Type, TommandHandlerWithResult<IUnitOfWorkResolver>> tommandHandlersWithResults,
                                 IReadOnlyDictionary<Type, TessageHandler<ITommand, IScopeResolver>> nonTransactionalTypermediaVoidTommandHandlers,
                                 IReadOnlyDictionary<Type, TommandHandlerWithResult<IScopeResolver>> nonTransactionalTypermediaTommandHandlersWithResults,
                                 IReadOnlyDictionary<Type, TessageHandlerWithResult<ITuery, IScopeResolver, object>> tueryHandlers,
                                 IReadOnlyList<Type> subscribedTeventTypes,
                                 bool allowsMissingDependencies,
                                 ITypeMap typeMap)
   {
      _teventHandlers = teventHandlers;
      TeventObserverRegistrations = teventObservers;
      DynamicObserverSubscriptionTypes = dynamicObserverSubscriptionTypes;
      _nonTransactionalTommands = nonTransactionalTommands;
      _voidTommandHandlers = voidTommandHandlers;
      _tommandHandlersWithResults = tommandHandlersWithResults;
      _nonTransactionalTypermediaVoidTommandHandlers = nonTransactionalTypermediaVoidTommandHandlers;
      _nonTransactionalTypermediaTommandHandlersWithResults = nonTransactionalTypermediaTommandHandlersWithResults;
      _tueryHandlers = tueryHandlers;
      _subscribedTeventTypes = subscribedTeventTypes;
      _allowsMissingDependencies = allowsMissingDependencies;
      _typeMap = typeMap;
      //Computed once, lazily: the projections assert that every advertised type has a type-id mapping, and a strictly-local
      //composition - which never advertises - must not be forced to map types it never sends anywhere.
      _handledRemoteTessageBusTypeIds = new Lazy<ISet<TypeId>>(ComputeHandledRemoteTessageBusTypeIds);
      _handledRemoteTypermediaTypeIds = new Lazy<ISet<TypeId>>(ComputeHandledRemoteTypermediaTypeIds);
   }

   ///<summary>The participation tevent handlers whose subscriptions match <paramref name="wrapperTeventType"/>, in the order they were<br/>
   /// registered, whatever types they subscribe to, as asynchronous delegates — see <see cref="GetMatchingTeventHandlerRegistrations"/>.</summary>
   public IReadOnlyList<Func<ITevent, IUnitOfWorkResolver, CancellationToken, Task>> GetTeventHandlers(Type wrapperTeventType) =>
      [..GetMatchingTeventHandlerRegistrations(wrapperTeventType).Select(it => (Func<ITevent, IUnitOfWorkResolver, CancellationToken, Task>)it.Handler.RunAsync)];

   ///<summary>The registrations of the participation tevent handlers whose subscriptions match <paramref name="wrapperTeventType"/>, in<br/>
   /// the order they were registered, whatever types they subscribe to. Every dispatch site invokes them one after another, in that<br/>
   /// order, inside a unit of work — the publisher's own for a local publish, the inbox processing's own for an exactly-once arrival,<br/>
   /// the direct dispatch's own for a best-effort arrival.</summary>
   ///<remarks>The order is a guarantee: a handler may depend on what the handlers registered before it did (Magnus, 2026-11-24).</remarks>
   //performance: Use static caching trick.
   internal IReadOnlyList<TeventHandlerRegistration> GetMatchingTeventHandlerRegistrations(Type wrapperTeventType) =>
      [.._teventHandlers.Where(it => it.IsMatchingWrapperType(wrapperTeventType))];

   ///<summary>Every composed tevent observer with its subscribed wrapper type — observation, the deliberately<br/>
   /// transaction-ignoring watch surface. The engine's <see cref="TeventObservationDispatcher"/> builds its per-observer FIFO<br/>
   /// dispatch queues from these; the transactional pipelines never touch them.</summary>
   internal IReadOnlyList<TeventObserverRegistration> TeventObserverRegistrations { get; }

   ///<summary>The tevent types an endpoint subscribed to with <see cref="Endpoints.EndpointBuilder.SubscribeForDynamicObservers{TTevent}"/>:<br/>
   /// in an endpoint, a dynamic observer may observe only tevents compatible with one of them.</summary>
   internal IReadOnlyList<Type> DynamicObserverSubscriptionTypes { get; }

   ///<summary>The one handler for the tommand type <paramref name="tommandType"/>, whose type declares no result, as an asynchronous<br/>
   /// delegate.</summary>
   public Func<ITommand, IUnitOfWorkResolver, CancellationToken, Task> GetVoidTommandHandler(Type tommandType) => GetRegisteredVoidTommandHandler(tommandType).RunAsync;

   ///<summary>The one handler for the tommand type <paramref name="tommandType"/>, whose result is returned to the caller, as an asynchronous<br/>
   /// delegate.</summary>
   public Func<ITommand, IUnitOfWorkResolver, CancellationToken, Task<object>> GetTommandHandlerWithResult(Type tommandType) => GetRegisteredTommandHandlerWithResult(tommandType).RunAsync;

   ///<summary>The one handler for the tuery type <paramref name="tueryType"/>, as an asynchronous delegate.</summary>
   public Func<ITuery, IScopeResolver, CancellationToken, Task<object>> GetTueryHandler(Type tueryType) => GetRegisteredTueryHandler(tueryType).RunAsync;

   ///<summary>The one handler for the tommand type <paramref name="tommandType"/>, whose type declares no result, in the form it was<br/>
   /// registered in.</summary>
   internal TessageHandler<ITommand, IUnitOfWorkResolver> GetRegisteredVoidTommandHandler(Type tommandType) =>
      _voidTommandHandlers.TryGetValue(tommandType, out var registration) ? registration.Handler : throw new NoHandlerException(tommandType);

   ///<summary>The one handler for the tommand type <paramref name="tommandType"/>, whose result is returned to the caller, in the form it was<br/>
   /// registered in.</summary>
   internal TessageHandlerWithResult<ITommand, IUnitOfWorkResolver, object> GetRegisteredTommandHandlerWithResult(Type tommandType) =>
      _tommandHandlersWithResults.TryGetValue(tommandType, out var registration) ? registration.Handler : throw new NoHandlerException(tommandType);

   ///<summary>The one handler for the non-transactional typermedia tommand type <paramref name="tommandType"/>, whose type declares no<br/>
   /// result, in the form it was registered in.</summary>
   internal TessageHandler<ITommand, IScopeResolver> GetNonTransactionalTypermediaVoidTommandHandler(Type tommandType) =>
      _nonTransactionalTypermediaVoidTommandHandlers.TryGetValue(tommandType, out var handler) ? handler : throw new NoHandlerException(tommandType);

   ///<summary>The one handler for the non-transactional typermedia tommand type <paramref name="tommandType"/>, whose result is returned to the<br/>
   /// caller, in the form it was registered in.</summary>
   internal TessageHandlerWithResult<ITommand, IScopeResolver, object> GetNonTransactionalTypermediaTommandHandlerWithResult(Type tommandType) =>
      _nonTransactionalTypermediaTommandHandlersWithResults.TryGetValue(tommandType, out var registration) ? registration.Handler : throw new NoHandlerException(tommandType);

   ///<summary>Whether the one handler of the typermedia tommand type <paramref name="tommandType"/>, whose type declares no result, was<br/>
   /// registered in its synchronous form, of whichever kind the tommand declares.</summary>
   internal bool IsVoidTypermediaTommandHandlerSynchronous(Type tommandType) =>
      tommandType.Is<INonTransactionalTypermediaTommand>()
         ? GetNonTransactionalTypermediaVoidTommandHandler(tommandType).IsSynchronous
         : GetRegisteredVoidTommandHandler(tommandType).IsSynchronous;

   ///<summary>Whether the one handler of the typermedia tommand type <paramref name="tommandType"/>, whose result is returned to the caller, was<br/>
   /// registered in its synchronous form, of whichever kind the tommand declares.</summary>
   internal bool IsTypermediaTommandHandlerWithResultSynchronous(Type tommandType) =>
      tommandType.Is<INonTransactionalTypermediaTommand>()
         ? GetNonTransactionalTypermediaTommandHandlerWithResult(tommandType).IsSynchronous
         : GetRegisteredTommandHandlerWithResult(tommandType).IsSynchronous;

   ///<summary>The one handler for the tuery type <paramref name="tueryType"/>, in the form it was registered in.</summary>
   internal TessageHandlerWithResult<ITuery, IScopeResolver, object> GetRegisteredTueryHandler(Type tueryType) =>
      _tueryHandlers.TryGetValue(tueryType, out var handler) ? handler : throw new NoHandlerException(tueryType);

   ///<summary>Whether this engine has a handler for <paramref name="tommandType"/>. The sender runs a local handler<br/>
   /// inline unless it is deferred (<see cref="IsTommandHandlingDeferred"/>). Only remote handling requires delivery<br/>
   /// across the endpoint boundary.</summary>
   internal bool HasTommandHandler(Type tommandType) => _nonTransactionalTommands.ContainsKey(tommandType)
                                                  || _voidTommandHandlers.ContainsKey(tommandType)
                                                  || _tommandHandlersWithResults.ContainsKey(tommandType)
                                                  || _nonTransactionalTypermediaVoidTommandHandlers.ContainsKey(tommandType)
                                                  || _nonTransactionalTypermediaTommandHandlersWithResults.ContainsKey(tommandType);

   internal NonTransactionalTommandRegistration? FindNonTransactionalTommandRegistration(Type type) => _nonTransactionalTommands.GetValueOrDefault(type);
   internal bool HasNonTransactionalHandlers => _nonTransactionalTommands.Count > 0;
   internal IReadOnlyCollection<NonTransactionalTommandRegistration> NonTransactionalRegistrations => [.._nonTransactionalTommands.Values.Distinct()];

   ///<summary>Whether the handler of the tommand type <paramref name="tommandType"/> is deferred: it never runs in its sender's<br/>
   /// unit of work, since the endpoint's inbox runs it in one of its own once the sender has committed — see<br/>
   /// <see cref="IDeferredTommandHandlerRegistrar"/>.</summary>
   internal bool IsTommandHandlingDeferred(Type tommandType) => _nonTransactionalTommands.ContainsKey(tommandType) || _voidTommandHandlers.TryGetValue(tommandType, out var registration) && registration.IsDeferred;

   ///<summary>How the endpoint's inbox handles the tommands of the type <paramref name="tommandType"/>, as their handler's<br/>
   /// registration chose. A tommand with no handler is handled as by default: each attempt to handle it fails with the<br/>
   /// <see cref="NoHandlerException"/> until it is marked failed.</summary>
   internal InboxHandlingChoices GetTommandInboxHandling(Type tommandType) =>
      _voidTommandHandlers.TryGetValue(tommandType, out var registration) ? registration.InboxHandling : InboxHandlingChoices.Default;

   ///<summary>How the endpoint's inbox handles a tevent whose wrapper is of <paramref name="wrapperTeventType"/>: its handlers run<br/>
   /// together, in one unit of work — see <see cref="InboxHandlingChoices.FromTeventHandlers"/>.</summary>
   internal InboxHandlingChoices GetTeventInboxHandling(Type wrapperTeventType) =>
      InboxHandlingChoices.FromTeventHandlers([.._teventHandlers.Where(it => it.IsMatchingWrapperType(wrapperTeventType)).Select(it => it.InboxHandling)]);

   ///<summary>Whether this handler map holds a handler for the single-handler tessage type <paramref name="tessageType"/> — a<br/>
   /// tommand of either shape, or a tuery. What readiness checks for the endpoint's own half: a type the endpoint itself<br/>
   /// serves is reachable in-boundary — inline for tommands, the strictly-local navigator for typermedia — needing no<br/>
   /// discovery and no route (see <c>IHandlerAvailability</c>).</summary>
   internal bool HasTommandOrTueryHandler(Type tessageType) => HasTommandHandler(tessageType) || _tueryHandlers.ContainsKey(tessageType);

   ///<summary>The engine's advertisement: the <see cref="TypeId"/> of every remotable, non-infrastructure tessage type this handler map<br/>
   /// serves, of every kind, in the form remote routing matches against — tevent subscriptions as their translated wrapper types,<br/>
   /// tommands and tueries as they stand. Computed once; asserts that every advertised type has a type-id mapping.</summary>
   internal ISet<TypeId> GetAdvertisedRemoteTessageTypeIds() => _handledRemoteTessageBusTypeIds.Value.Union(_handledRemoteTypermediaTypeIds.Value).ToHashSet();

   ///<summary>Asserts that <paramref name="container"/> can supply what every handler and observer in this handler map takes as<br/>
   /// parameters. One that it can't supply would fail every time it runs, so the assertion fails naming each of them, unless the<br/>
   /// composition allowed it: <see cref="ITessageBusHandlerRegistrar.AllowMissingDependencies"/>.</summary>
   ///<remarks>What a handler resolves itself, from an <see cref="IScopeResolver"/> or <see cref="IUnitOfWorkResolver"/> it takes, isn't known here.</remarks>
   internal void AssertContainerSuppliesHandlerDependencies(IDependencyInjectionContainer container)
   {
      if(_allowsMissingDependencies) return;
      IReadOnlyList<string> missingServices = [..GetHandlerDependencies().SelectMany(it => it.DescribeMissingServices(container))];
      State.Assert(missingServices.Count == 0,
                   () => $"These handlers would fail every time they run, because the container can't supply what they depend on:{string.Concat(missingServices.Select(it => $"{Environment.NewLine}- {it}"))}");
   }

   IEnumerable<HandlerDependencies> GetHandlerDependencies() =>
   [
      .._teventHandlers.Select(it => new HandlerDependencies($"The handler of the tevent {it.SubscribedTeventType.FullName}", it.Handler.Dependencies)),
      ..TeventObserverRegistrations.Select(it => new HandlerDependencies($"The observer of the tevent {it.SubscribedTeventType.FullName}", it.Dependencies)),
      .._nonTransactionalTommands.Select(it => TommandHandlerDependencies(it.Key, it.Value.Dependencies)),
      .._voidTommandHandlers.Select(it => TommandHandlerDependencies(it.Key, it.Value.Handler.Dependencies)),
      .._tommandHandlersWithResults.Select(it => TommandHandlerDependencies(it.Key, it.Value.Handler.Dependencies)),
      .._nonTransactionalTypermediaVoidTommandHandlers.Select(it => TommandHandlerDependencies(it.Key, it.Value.Dependencies)),
      .._nonTransactionalTypermediaTommandHandlersWithResults.Select(it => TommandHandlerDependencies(it.Key, it.Value.Handler.Dependencies)),
      .._tueryHandlers.Select(it => new HandlerDependencies($"The handler of the tuery {it.Key.FullName}", it.Value.Dependencies))
   ];

   static HandlerDependencies TommandHandlerDependencies(Type tommandType, IReadOnlyList<Type> dependencies) => new($"The handler of the tommand {tommandType.FullName}", dependencies);

   ///<summary>Registered tessage types that require an exactly-once endpoint. Observation subscriptions count too,<br/>
   /// since the inbox must receive the tevent exactly once even if only observers subscribe to it.</summary>
   internal IReadOnlyList<Type> GetRegisteredTypesRequiringExactlyOnceDelivery()
   {
      //Both subscription kinds count: an observation subscription joins the advertisement too, and observing a remote exactly-once tevent still requires receiving it exactly-once.
      var teventTypes = _subscribedTeventTypes
                       .Where(subscribedType => PublisherTevent.GetWrapperInterfaceType(subscribedType).Is<IPublisherTevent<IExactlyOnceTevent>>());

      var tommandTypes = _voidTommandHandlers.Keys.Where(tommandType => tommandType.Is<IExactlyOnceTommand>());

      return [..tommandTypes.Concat(_nonTransactionalTommands.Keys).Concat(teventTypes)];
   }

   ISet<TypeId> ComputeHandledRemoteTessageBusTypeIds()
   {
      //A tevent subscription is advertised in its translated form - the wrapper type matching every wrapping of the subscribed type - because that is the type remote
      //routing matches wrapped tevents against. Advertised = routable: the filter is the exact shape the routers build tevent routes from (wrapper-of-remotable), so a
      //subscription to a type outside it is a purely local subscription, truthfully absent from the advertisement.
      var handledTeventTypes = _subscribedTeventTypes
                              .Select(PublisherTevent.GetWrapperInterfaceType)
                              .Where(wrapperType => wrapperType.Is<IPublisherTevent<IRemotableTevent>>());

      //The TessageBus tommand partition is the exactly-once tommands; typermedia tommands are the typermedia partition's. A remotable
      //tommand handler of NEITHER kind would advertise a type no route can ever serve - a silently unreachable handler. Every
      //advertised type must get a route - fail loud instead.
      var remotableVoidTommandTypes = _voidTommandHandlers.Keys
                                                          .Where(tommandType => tommandType.Implements<IRemotableTessage>())
                                                          .ToArray();
      var handledTommandTypes = remotableVoidTommandTypes.Where(tommandType => tommandType.Is<IExactlyOnceTommand>()).ToArray();

      var unroutableTommandTypes = remotableVoidTommandTypes.Where(tommandType => !tommandType.Is<IExactlyOnceTommand>() && !tommandType.Is<IAtMostOnceTypermediaTommand>()).ToArray();
      State.Assert(unroutableTommandTypes.Length == 0,
                   $"These registered remotable tommand handler types would be advertised, but no route can ever serve them - a remotable tommand is either exactly-once TessageBus ({nameof(IExactlyOnceTommand)}) or at-most-once typermedia ({nameof(IAtMostOnceTypermediaTommand)}): {string.Join(", ", unroutableTommandTypes.Select(it => it.FullName))}.");

      var handledTypes = handledTommandTypes.Concat(_nonTransactionalTommands.Keys)
                        .Concat(handledTeventTypes)
                        .ToHashSet();

      _typeMap.AssertMappingsExistFor(handledTypes);

      return handledTypes.Select(_typeMap.GetId)
                         .ToHashSet();
   }

   ISet<TypeId> ComputeHandledRemoteTypermediaTypeIds()
   {
      var handledTypes = _tommandHandlersWithResults.Keys
                                                    .Concat(_tueryHandlers.Keys)
                                                    .Concat(_voidTommandHandlers.Keys.Where(tommandType => tommandType.Is<IAtMostOnceTypermediaTommand>()))
                                                    .Concat(_nonTransactionalTypermediaVoidTommandHandlers.Keys)
                                                    .Concat(_nonTransactionalTypermediaTommandHandlersWithResults.Keys)
                                                    .Where(tessageType => tessageType.Implements<IRemotableTessage>())
                                                    .ToHashSet();

      var remoteResultTypes = _tommandHandlersWithResults.Select(it => (TommandType: it.Key, it.Value.ResultType))
                                                         .Concat(_nonTransactionalTypermediaTommandHandlersWithResults.Select(it => (TommandType: it.Key, it.Value.ResultType)))
                                                         .Where(handler => handler.TommandType.Implements<IRemotableTessage>())
                                                         .Where(handler => handler.ResultType.Implements<IRemotableTessage>())
                                                         .Select(handler => handler.ResultType)
                                                         .ToList();

      var typesNeedingMappings = handledTypes.Concat(remoteResultTypes);

      _typeMap.AssertMappingsExistFor(typesNeedingMappings);

      return handledTypes.Select(_typeMap.GetId)
                         .ToHashSet();
   }

   //A named registration rather than a bare tuple: the advertisement needs the result type - a remotable tommand's remotable result must have a type-id mapping too.
   internal class TommandHandlerWithResult<TContext>(Type resultType, TessageHandlerWithResult<ITommand, TContext, object> handler)
   {
      internal Type ResultType { get; } = resultType;
      internal TessageHandlerWithResult<ITommand, TContext, object> Handler { get; } = handler;
   }
}
