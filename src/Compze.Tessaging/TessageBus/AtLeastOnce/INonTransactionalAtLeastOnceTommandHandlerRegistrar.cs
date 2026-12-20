using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>Registers a domain method that performs its work outside a transaction, and the policy that governs its handling attempts.</summary>
public interface INonTransactionalAtLeastOnceTommandHandlerRegistrar
{
   internal INonTransactionalAtLeastOnceTommandHandlerRegistrar Register<TTommand>(Func<TTommand, IScopeResolver, Func<TommandHandlerResult>> bind, TommandExecutionPolicy<TTommand> policy)
      where TTommand : IAtLeastOnceTommand;

   internal INonTransactionalAtLeastOnceTommandHandlerRegistrar Register<TTommand>(Func<TTommand, IScopeResolver, Func<Task<TommandHandlerResult>>> bind, TommandExecutionPolicy<TTommand> policy)
      where TTommand : IAtLeastOnceTommand;
}
