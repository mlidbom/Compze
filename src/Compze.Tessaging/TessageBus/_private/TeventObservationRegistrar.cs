using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

sealed class TeventObservationRegistrar : ITeventObservationRegistrar
{
   readonly Action<TeventObserverRegistration> _addObserver;
   bool _callbackHasEnded;

   internal TeventObservationRegistrar(Action<TeventObserverRegistration> addObserver) => _addObserver = addObserver;

   public ITeventObservationRegistrar ForTevent<TTevent>(Func<TTevent, IScopeResolver, Task> observer) where TTevent : ITevent =>
      Add(TeventObserverRegistration.ForEachTevent(observer));

   //One dispatch path: a synchronous observer is an async one whose task has completed by the time it returns.
   public ITeventObservationRegistrar ForTevent<TTevent>(Action<TTevent, IScopeResolver> observer) where TTevent : ITevent =>
      ForTevent<TTevent>((tevent, scope) =>
      {
         observer(tevent, scope);
         return Task.CompletedTask;
      });

   public ITeventObservationRegistrar ForTeventsOfEachUnitOfWork<TTevent>(Func<IReadOnlyList<TTevent>, IScopeResolver, Task> observer) where TTevent : ITevent =>
      Add(TeventObserverRegistration.ForTeventsOfEachUnitOfWork(observer));

   //One dispatch path, as for ForTevent.
   public ITeventObservationRegistrar ForTeventsOfEachUnitOfWork<TTevent>(Action<IReadOnlyList<TTevent>, IScopeResolver> observer) where TTevent : ITevent =>
      ForTeventsOfEachUnitOfWork<TTevent>((tevents, scope) =>
      {
         observer(tevents, scope);
         return Task.CompletedTask;
      });

   internal void EndCallback() => _callbackHasEnded = true;

   TeventObservationRegistrar Add(TeventObserverRegistration observer)
   {
      AssertUsedOnlyInsideItsCallback();
      _addObserver(observer);
      return this;
   }

   void AssertUsedOnlyInsideItsCallback() =>
      State.Assert(!_callbackHasEnded,
                   () => $"This {nameof(TeventObservationRegistrar)}'s declaration callback has ended, and the registrar exists only inside it: the callback's end is the registration's end, so nothing can hold a registrar and add observers later. Declare every observer inside the ObserveTevents callback.");
}
