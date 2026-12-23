using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

sealed class NonTransactionalTommandHandlerRegistrar(TessageHandlerRegistrations registrations) : HandlerRegistrar, INonTransactionalAtLeastOnceTommandHandlerRegistrar
{
   readonly TessageHandlerRegistrations _registrations = registrations;

   INonTransactionalAtLeastOnceTommandHandlerRegistrar INonTransactionalAtLeastOnceTommandHandlerRegistrar.Register<TTommand>(
      BoundHandler<Func<TTommand, IScopeResolver, Func<TommandHandlerResult>>> handler, TommandExecutionPolicy<TTommand> policy) =>
      Register<TTommand>(NonTransactionalTommandRegistration.Create(handler, policy));

   INonTransactionalAtLeastOnceTommandHandlerRegistrar INonTransactionalAtLeastOnceTommandHandlerRegistrar.Register<TTommand>(
      BoundHandler<Func<TTommand, IScopeResolver, Func<Task<TommandHandlerResult>>>> handler, TommandExecutionPolicy<TTommand> policy) =>
      Register<TTommand>(NonTransactionalTommandRegistration.Create(handler, policy));

   INonTransactionalAtLeastOnceTommandHandlerRegistrar Register<TTommand>(NonTransactionalTommandRegistration registration) where TTommand : IAtLeastOnceTommand
   {
      AssertCallbackActive();
      _registrations.AddNonTransactionalTommandHandler<TTommand>(registration);
      return this;
   }
}
