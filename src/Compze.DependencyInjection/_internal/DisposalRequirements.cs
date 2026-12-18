namespace Compze.DependencyInjection._internal;

///<summary>One per container or scope. The first async-only component it owns is enough to refuse synchronous disposal<br/>
/// before any component is touched. Ownership and the order of disposal stay with the adapter.</summary>
sealed class DisposalRequirements
{
   Type? _asyncOnlyComponent;

   internal void RequiresAsyncDisposal(IAsyncDisposable component) =>
      Interlocked.CompareExchange(ref _asyncOnlyComponent, component.GetType(), null);

   internal Type? ComponentRequiringAsyncDisposal => Volatile.Read(ref _asyncOnlyComponent);

   internal void AssertCanDisposeSynchronously()
   {
      if(ComponentRequiringAsyncDisposal is {} component)
         throw new InvalidOperationException($"Component '{component.FullName}' implements only {nameof(IAsyncDisposable)}. Use {nameof(IAsyncDisposable.DisposeAsync)} instead of {nameof(IDisposable.Dispose)}. Nothing has been disposed.");
   }
}
