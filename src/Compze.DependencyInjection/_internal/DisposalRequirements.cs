using System.Collections.Concurrent;
using Compze.Threading.Tasks;

namespace Compze.DependencyInjection._internal;

///<summary>One per container or scope. The first async-only component it owns is enough to refuse synchronous disposal<br/>
/// before any component is touched. Ownership and the order of disposal stay with the adapter.</summary>
sealed class DisposalRequirements
{
   //The first async-only component (Type) or the runner that sealed the scope (string). Only one can win.
   object? _requirement;
   ConcurrentQueue<Task>? _rejectedComponents;

   internal Type? ComponentRequiringAsyncDisposal => Volatile.Read(ref _requirement) as Type;

   internal void AssertCanDisposeSynchronously()
   {
      if(ComponentRequiringAsyncDisposal is {} component)
         throw new InvalidOperationException($"Component '{component.FullName}' implements only {nameof(IAsyncDisposable)}. Use {nameof(IAsyncDisposable.DisposeAsync)} instead of {nameof(IDisposable.Dispose)}. Nothing has been disposed.");
   }

   ///<summary>Before a synchronous run ends, refuse it if its scope already needs asynchronous disposal. From<br/>
   /// then on, refuse any such component at resolution, including in callbacks that run after the run's work.</summary>
   internal void SealForSynchronousDisposal(string asynchronousRunner)
   {
      if(Interlocked.CompareExchange(ref _requirement, asynchronousRunner, null) is Type component)
         throw Refusal(component, asynchronousRunner);
   }

   internal void AssertCanCreate(Type component)
   {
      if(Volatile.Read(ref _requirement) is string asynchronousRunner)
         throw Refusal(component, asynchronousRunner);
   }

   internal void RequiresAsyncDisposal(IAsyncDisposable component)
   {
      if(Interlocked.CompareExchange(ref _requirement, component.GetType(), null) is not string asynchronousRunner) return;

      //Only the result revealed what the factory created. It hasn't reached the provider, so we own it.
      LazyInitializer.EnsureInitialized(ref _rejectedComponents).Enqueue(DisposeRejectedComponentAsync(component));
      throw Refusal(component.GetType(), asynchronousRunner);
   }

   static InvalidOperationException Refusal(Type component, string asynchronousRunner) =>
      new($"Component '{component.FullName}' requires {nameof(IAsyncDisposable.DisposeAsync)}. Use {asynchronousRunner} for work that resolves this component.");

   static async Task DisposeRejectedComponentAsync(IAsyncDisposable component) => await component.DisposeAsync().caf();

   internal IEnumerable<Task> RejectedComponents => _rejectedComponents is {} tasks ? tasks : [];
   internal bool RequiresAsyncCleanup => ComponentRequiringAsyncDisposal != null || _rejectedComponents != null;
}
