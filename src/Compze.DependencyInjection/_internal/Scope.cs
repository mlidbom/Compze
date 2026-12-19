using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection._private;
using Compze.Threading.Tasks;
using Compze.SystemBX;

namespace Compze.DependencyInjection._internal;

sealed class Scope<TScope>(IScopeResolver resolver, TScope scope, DisposalRequirements requirements, PendingScopeDisposals pendingScopeDisposals) : IScope, IScopeOfASynchronousRun
   where TScope : IDisposable, IAsyncDisposable
{
   readonly TScope _scope = scope;
   readonly DisposalRequirements _requirements = requirements;
   readonly PendingScopeDisposals _pendingScopeDisposals = pendingScopeDisposals;
   bool _disposalHasBegun;

   ///<summary>Ends the scope of a synchronous run, which has already thrown if the scope needs asynchronous disposal: then the<br/>
   /// container finishes its <see cref="DisposeAsync"/> when disposed and reports its failures.</summary>
   public void EndSynchronousRun()
   {
      if(_requirements.RequiresAsyncCleanup) _pendingScopeDisposals.Add(DisposeAsync().AsTask());
      else Dispose();
   }

   public IScopeResolver Resolver { get; } = resolver;

   public void Dispose()
   {
      if(_disposalHasBegun) return;
      _requirements.AssertCanDisposeSynchronously();
      _disposalHasBegun = true;
      var failures = new FailureGatherer();
      foreach(var rejected in _requirements.RejectedComponents)
         failures.Add(rejected.Failures);
      failures.Run(_scope.Dispose);
      failures.ThrowIfAny(SeveralComponentsFailedToDispose);
   }

   public async ValueTask DisposeAsync()
   {
      if(_disposalHasBegun) return;
      _disposalHasBegun = true;
      var failures = new FailureGatherer();
      //A rejected component may use the scope's other components while it disposes, so its disposal ends first.
      foreach(var rejected in _requirements.RejectedComponents)
         await failures.RunAsync(() => rejected.Disposal).caf();
      await failures.RunAsync(() => _scope.DisposeAsync().AsTask()).caf();
      failures.ThrowIfAny(SeveralComponentsFailedToDispose);
   }

   const string SeveralComponentsFailedToDispose = "Several components of the scope failed to dispose.";
}
