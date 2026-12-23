using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;

namespace Compze.Tessaging.TessageBus._private;

sealed class DeferredTessageBusHandlerRegistrar : HandlerRegistrar, IDeferredTommandHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations;

   internal DeferredTessageBusHandlerRegistrar(TessageHandlerRegistrations registrations) => _registrations = registrations;

   public IDeferredTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand =>
      Register(TessageHandler<TTommand, IUnitOfWorkResolver>.Asynchronous(handler), order, transactionTimeout);

   public IDeferredTommandHandlerRegistrar Register<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order, TimeSpan? transactionTimeout) where TTommand : IExactlyOnceTommand
   {
      //review-naming: the parameters order and transactionTimeout, as the design named them (2026-11-27), on every verb that takes them.
      AssertCallbackActive();
      _registrations.AddDeferredTommandHandler(handler, order, transactionTimeout);
      return this;
   }
}
