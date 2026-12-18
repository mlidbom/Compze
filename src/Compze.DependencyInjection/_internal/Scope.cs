using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection._private;
using Compze.Threading.Tasks;
using Compze.SystemBX;

namespace Compze.DependencyInjection._internal;

sealed class Scope<TScope>(IScopeResolver resolver, TScope scope, DisposalRequirements requirements, StopsThatPrecedeDisposal stops) : IScope, IScopeOfASynchronousRun
   where TScope : IDisposable, IAsyncDisposable
{
   readonly TScope _scope = scope;
   readonly DisposalRequirements _requirements = requirements;
   readonly StopsThatPrecedeDisposal _stops = stops;
   bool _disposalHasBegun;

   public void SealForSynchronousDisposal(string asynchronousRunner) => _requirements.SealForSynchronousDisposal(asynchronousRunner);

   public void EndSynchronousRun()
   {
      if(_requirements.RequiresAsyncCleanup) _stops.TrackScopeDisposal(ReleaseAfterRefusalAsync());
      else Dispose();
   }

   ///<summary>Keep the scope's dependencies alive until any rejected factory results have finished disposing.</summary>
   async Task ReleaseAfterRefusalAsync()
   {
      var failures = new FailureGatherer();
      foreach(var cleanup in _requirements.RejectedComponents)
         await failures.RunAsync(() => cleanup).caf();
      await failures.RunAsync(() => DisposeAsync().AsTask()).caf();
      failures.ThrowIfAny("Several components failed to dispose after a synchronous run.");
   }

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
