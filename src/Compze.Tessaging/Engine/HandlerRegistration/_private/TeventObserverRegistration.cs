using Compze.Tessaging.Engine._private;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Validation._internal;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>One tevent observer, as the engine holds it: a composed observer, declared at composition, in the<br/>
/// <see cref="TessageHandlerMap"/>, or a dynamic observer, created through <see cref="IDynamicTeventObservers"/> while the engine<br/>
/// runs, which ends when what creating it returned is disposed. It pairs the wrapper routing key its subscription translates to<br/>
/// with the observing delegate. The engine's <see cref="TeventObservationDispatcher"/> builds one FIFO dispatch queue for each,<br/>
/// so each observer sees its observed tevents in order while never blocking, or being blocked by, another observer.</summary>
///<remarks>An observation is the list of wrapped tevents passed to one observer call. A <see cref="PerTevent"/><br/>
/// registration receives one observation per matching tevent. A <see cref="PerUnitOfWork"/> registration receives<br/>
/// one observation per committed unit of work with matching tevents, in publication order.</remarks>
abstract partial class TeventObserverRegistration
{
   TeventObserverRegistration(Type subscribedTeventType, IReadOnlyList<Type> dependencies)
   {
      SubscribedTeventType = subscribedTeventType;
      Dependencies = dependencies;
      SubscribedWrapperType = PublisherTevent.GetWrapperInterfaceType(subscribedTeventType);
   }

   ///<summary>An observer called once for each tevent compatible with <typeparamref name="TTevent"/>. A subscription to a wrapper<br/>
   /// type receives the wrapper, and one to an inner tevent type the unwrapped tevent, as participation subscriptions do.</summary>
   internal static TeventObserverRegistration ForEachTevent<TTevent>(BoundHandler<Func<TTevent, IScopeResolver, Task>> observer) where TTevent : ITevent
   {
      TessageInspector.AssertValidForSubscription<TTevent>();
      return new PerTevent(typeof(TTevent), observer.Dependencies, (wrappedTevent, scope) => observer.Handler(GetSubscribedTevent<TTevent>(wrappedTevent), scope));
   }

   ///<summary>The synchronous form of <see cref="ForEachTevent{TTevent}(BoundHandler{Func{TTevent,IScopeResolver,Task}})"/>.</summary>
   internal static TeventObserverRegistration ForEachTevent<TTevent>(BoundHandler<Action<TTevent, IScopeResolver>> observer) where TTevent : ITevent =>
      ForEachTevent(ReturningCompletedTask(observer));

   ///<summary>An observer called once for each committed unit of work that published tevents compatible with<br/>
   /// <typeparamref name="TTevent"/>, with those tevents as one list, in publish order.</summary>
   internal static TeventObserverRegistration ForTeventsPerUnitOfWork<TTevent>(BoundHandler<Func<IReadOnlyList<TTevent>, IScopeResolver, Task>> observer) where TTevent : ITevent
   {
      TessageInspector.AssertValidForSubscription<TTevent>();
      return new PerUnitOfWork(typeof(TTevent), observer.Dependencies, (wrappedTevents, scope) => observer.Handler([..wrappedTevents.Select(GetSubscribedTevent<TTevent>)], scope));
   }

   ///<summary>The synchronous form of <see cref="ForTeventsPerUnitOfWork{TTevent}(BoundHandler{Func{IReadOnlyList{TTevent},IScopeResolver,Task}})"/>.</summary>
   internal static TeventObserverRegistration ForTeventsPerUnitOfWork<TTevent>(BoundHandler<Action<IReadOnlyList<TTevent>, IScopeResolver>> observer) where TTevent : ITevent =>
      ForTeventsPerUnitOfWork(ReturningCompletedTask(observer));

   ///<summary>One dispatch path: a synchronous observer is an asynchronous one whose task has completed by the time it returns.</summary>
   static BoundHandler<Func<TObserved, IScopeResolver, Task>> ReturningCompletedTask<TObserved>(BoundHandler<Action<TObserved, IScopeResolver>> observer) =>
      new((observed, scope) =>
      {
         observer.Handler(observed, scope);
         return Task.CompletedTask;
      }, observer.Dependencies);

   ///<summary>The tevent type the subscription names. A composed observer's joins the types the endpoint advertises to its<br/>
   /// peers, so that an observation-only subscription still pulls the tevent across the wire.</summary>
   internal Type SubscribedTeventType { get; }

   ///<summary>The service types the container must supply for the observer to run: as <see cref="TessageHandler{TTessage,TContext}.Dependencies"/>.</summary>
   internal IReadOnlyList<Type> Dependencies { get; }

   ///<summary>The wrapper type this observer's subscription matches: the routing key every dispatch site's wrapper type is tested<br/>
   /// against, exactly as participation subscriptions are keyed.</summary>
   Type SubscribedWrapperType { get; }

   ///<summary>Whether this observer's subscription matches <paramref name="wrapperTeventType"/>: tevent compatibility through the<br/>
   /// type hierarchy, the same rule participation routing uses.</summary>
   internal bool IsMatchingWrapperType(Type wrapperTeventType) => SubscribedWrapperType.IsAssignableFrom(wrapperTeventType);

   ///<summary>Whether every tevent this observer observes is compatible with <paramref name="teventType"/>, such as a tevent type<br/>
   /// an endpoint subscribed to for its dynamic observers: its subscription is to that type or to one compatible with it.</summary>
   internal bool IsSubscriptionCoveredBy(Type teventType) =>
      PublisherTevent.GetWrapperInterfaceType(teventType).IsAssignableFrom(SubscribedWrapperType);

   ///<summary>The observations that <paramref name="committedTevents"/>, the tevents one unit of work committed, in publish order,<br/>
   /// give this observer.</summary>
   internal abstract IEnumerable<IReadOnlyList<IPublisherTevent<ITevent>>> GetObservations(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents);

   ///<summary>Calls the observer with <paramref name="observation"/>, in <paramref name="scope"/>, the fresh scope of the call.</summary>
   internal abstract Task ObserveAsync(IReadOnlyList<IPublisherTevent<ITevent>> observation, IScopeResolver scope);

   ///<summary>The tevents of <paramref name="committedTevents"/> this observer's subscription matches, in publish order.</summary>
   IEnumerable<IPublisherTevent<ITevent>> GetMatchingTevents(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents) =>
      committedTevents.Where(it => IsMatchingWrapperType(it.GetType()));

   static TTevent GetSubscribedTevent<TTevent>(IPublisherTevent<ITevent> wrappedTevent) where TTevent : ITevent =>
      typeof(TTevent).Is<IPublisherTevent<ITevent>>() ? (TTevent)wrappedTevent : (TTevent)wrappedTevent.Tevent;
}
