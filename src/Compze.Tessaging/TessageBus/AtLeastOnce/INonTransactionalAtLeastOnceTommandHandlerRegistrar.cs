using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>Registers a domain method that performs its work outside a transaction, and the policy that governs its handling attempts.</summary>
public interface INonTransactionalAtLeastOnceTommandHandlerRegistrar
{
   internal INonTransactionalAtLeastOnceTommandHandlerRegistrar Register<TTommand>(BoundHandler<Func<TTommand, IScopeResolver, Func<TommandHandlerResult>>> handler, TommandExecutionPolicy<TTommand> policy)
      where TTommand : IAtLeastOnceTommand;

   internal INonTransactionalAtLeastOnceTommandHandlerRegistrar Register<TTommand>(BoundHandler<Func<TTommand, IScopeResolver, Func<Task<TommandHandlerResult>>>> handler, TommandExecutionPolicy<TTommand> policy)
      where TTommand : IAtLeastOnceTommand;
}
