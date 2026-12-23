using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using static Compze.Tessaging.Engine.HandlerRegistration._private.HandlerBinder<Compze.DependencyInjection.Abstractions.IScopeResolver>;

namespace Compze.Tessaging.TessageBus._private;

sealed class TeventObservationRegistrar : HandlerRegistrar, ITeventObservationRegistrar
{
   readonly Action<TeventObserverRegistration> _addObserver;

   internal TeventObservationRegistrar(Action<TeventObserverRegistration> addObserver) => _addObserver = addObserver;

   public ITeventObservationRegistrar ForTevent<TTevent>(Func<TTevent, IScopeResolver, Task> observer) where TTevent : ITevent =>
      Register(TeventObserverRegistration.ForEachTevent(Bind(observer)));

   public ITeventObservationRegistrar ForTevent<TTevent>(Action<TTevent, IScopeResolver> observer) where TTevent : ITevent =>
      Register(TeventObserverRegistration.ForEachTevent(Bind(observer)));

   public ITeventObservationRegistrar ForTeventsPerUnitOfWork<TTevent>(Func<IReadOnlyList<TTevent>, IScopeResolver, Task> observer) where TTevent : ITevent =>
      Register(TeventObserverRegistration.ForTeventsPerUnitOfWork(Bind(observer)));

   public ITeventObservationRegistrar ForTeventsPerUnitOfWork<TTevent>(Action<IReadOnlyList<TTevent>, IScopeResolver> observer) where TTevent : ITevent =>
      Register(TeventObserverRegistration.ForTeventsPerUnitOfWork(Bind(observer)));

   public ITeventObservationRegistrar Register(TeventObserverRegistration observer)
   {
      AssertCallbackActive();
      _addObserver(observer);
      return this;
   }
}
