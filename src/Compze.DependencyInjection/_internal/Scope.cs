using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection._private;
using Compze.Threading.Tasks;

namespace Compze.DependencyInjection._internal;

sealed class Scope<TScope>(IScopeResolver resolver, TScope scope, DisposalRequirements requirements) : IScope, IScopeOfASynchronousRun
   where TScope : IDisposable, IAsyncDisposable
{
   readonly TScope _scope = scope;
   readonly DisposalRequirements _requirements = requirements;
   bool _disposalHasBegun;

   public Type? ComponentRequiringAsyncDisposal => _requirements.ComponentRequiringAsyncDisposal;

   public IScopeResolver Resolver { get; } = resolver;

   public void Dispose()
   {
      if(_disposalHasBegun) return;
      _requirements.AssertCanDisposeSynchronously();
      _disposalHasBegun = true;
      _scope.Dispose();
   }

   public async ValueTask DisposeAsync()
   {
      if(_disposalHasBegun) return;
      _disposalHasBegun = true;
      await _scope.DisposeAsync().caf();
   }
}
