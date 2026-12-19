using System.Collections.Concurrent;
using Compze.Threading.Tasks;

namespace Compze.DependencyInjection._internal;

///<summary>One per container or scope. The first async-only component it owns is enough to refuse synchronous disposal<br/>
/// before any component is touched. Ownership and the order of disposal stay with the adapter.</summary>
sealed class DisposalRequirements
{
   static readonly object SynchronousDisposalRequired = new();

   //The first async-only component (Type), or SynchronousDisposalRequired once synchronous dispose methods are required. Only one can win.
   object? _requirement;
   ConcurrentQueue<RejectedComponent>? _rejectedComponents;

   Type? ComponentRequiringAsyncDisposal => Volatile.Read(ref _requirement) as Type;
   bool SynchronousDisposeMethodsAreRequired => ReferenceEquals(Volatile.Read(ref _requirement), SynchronousDisposalRequired);

   internal void AssertCanDisposeSynchronously()
   {
      if(ComponentRequiringAsyncDisposal is {} component)
         throw new InvalidOperationException($"Component '{component.FullName}' implements only {nameof(IAsyncDisposable)}. Use {nameof(IAsyncDisposable.DisposeAsync)} instead of {nameof(IDisposable.Dispose)}. Nothing has been disposed.");
      if(RejectedComponents.FirstOrDefault(it => !it.Disposal.IsCompleted) is {} stillDisposing)
         throw new InvalidOperationException($"Component '{stillDisposing.Type.FullName}', which this scope rejected, is still disposing asynchronously. Use {nameof(IAsyncDisposable.DisposeAsync)} instead of {nameof(IDisposable.Dispose)}. Nothing has been disposed.");
   }

   ///<summary>Before a synchronous run ends, refuse it if its scope already needs asynchronous disposal. From<br/>
   /// then on, refuse any such component at resolution, including in callbacks that run after the run's work.</summary>
   internal void RequireSynchronousDisposeMethodOfAllResolvedComponents()
   {
      if(Interlocked.CompareExchange(ref _requirement, SynchronousDisposalRequired, null) is Type component)
         throw BuildRequirementsViolationException(component);
   }

   internal void AssertCanCreate(Type component)
   {
      if(SynchronousDisposeMethodsAreRequired) throw BuildRequirementsViolationException(component);
   }

   internal void RequiresAsyncDisposal(IAsyncDisposable component)
   {
      if(!ReferenceEquals(Interlocked.CompareExchange(ref _requirement, component.GetType(), null), SynchronousDisposalRequired)) return;

      //Only the result revealed what the factory created. It hasn't reached the provider, so we own it.
      LazyInitializer.EnsureInitialized(ref _rejectedComponents).Enqueue(new RejectedComponent(component));
      throw BuildRequirementsViolationException(component.GetType());
   }

   static InvalidOperationException BuildRequirementsViolationException(Type component) =>
      new($"Component '{component.FullName}' requires {nameof(IAsyncDisposable.DisposeAsync)}, and this scope will be disposed synchronously. Use the asynchronous form of the runner that runs this work.");

   internal IEnumerable<RejectedComponent> RejectedComponents => _rejectedComponents is {} rejected ? rejected : [];
   internal bool RequiresAsyncCleanup => ComponentRequiringAsyncDisposal != null || _rejectedComponents != null;

   ///<summary>An async-only component that a factory created after synchronous dispose methods were required. Nobody else holds it,<br/>
   /// so its disposal begins as it is rejected, and the scope's disposal waits for it.</summary>
   internal sealed class RejectedComponent
   {
      internal RejectedComponent(IAsyncDisposable component)
      {
         Type = component.GetType();
         Disposal = DisposeAsync(component);
      }

      internal Type Type { get; }
      internal Task Disposal { get; }

      ///<summary>What the <see cref="Disposal"/> failed with, once it has ended.</summary>
      internal IEnumerable<Exception> Failures => Disposal switch
      {
         { Exception: {} failure } => failure.InnerExceptions,
         { IsCanceled: true }      => [new TaskCanceledException(Disposal)],
         _                         => []
      };

      static async Task DisposeAsync(IAsyncDisposable component) => await component.DisposeAsync().caf();
   }
}
