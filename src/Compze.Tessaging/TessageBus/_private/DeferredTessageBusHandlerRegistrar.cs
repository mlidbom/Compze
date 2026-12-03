using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private;

sealed class DeferredTessageBusHandlerRegistrar : HandlerRegistrar, IDeferredTommandHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;

   internal DeferredTessageBusHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public IDeferredTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand
   {
      //review-naming: the parameters order and transactionTimeout, as the design named them (2026-11-27), on every verb that takes them.
      AssertUsedOnlyInsideItsCallback();
      _registrations.AddDeferredTommandHandler(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(handler), order, transactionTimeout);
      return this;
   }
}
