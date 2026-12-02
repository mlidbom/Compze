using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

sealed class DeferredTessageBusHandlerRegistrar : IDeferredTommandHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;
   bool _callbackHasEnded;

   internal DeferredTessageBusHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public IDeferredTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand
   {
      //review-naming: the parameters order and transactionTimeout, as the design named them (2026-11-27), on every verb that takes them.
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddDeferredTommandHandler(handler, order, transactionTimeout);
      return this;
   }

   internal void EndCallback() => _callbackHasEnded = true;

   void AssertUsedOnlyInsideItsCallback() =>
      State.Assert(!_callbackHasEnded,
                   () => $"This {nameof(DeferredTessageBusHandlerRegistrar)}'s declaration callback has ended, and the registrar exists only inside it: the callback's end is the registration's end, so nothing can hold a registrar and mutate the engine later. Declare every deferred handler inside the {nameof(ExactlyOnceEndpointBuilder.RegisterDeferredTessageBusHandlers)} callback.");
}
