using System.Collections.Concurrent;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DependencyInjection._internal;

///<summary>The disposable components of the <see cref="Lifestyle.TrackedTransient"/> lifestyle that a container, or one of its scopes,<br/>
/// created: it disposes them when the container or the scope is disposed. For the adapters of containers that don't dispose the<br/>
/// transient components they create, Compze.DependencyInjection.DryIoc's and Compze.DependencyInjection.LightInject's.</summary>
sealed class DisposableTracker
{
   readonly ConcurrentBag<object> _trackedInstances = new();

   ///<summary>Keeps <paramref name="instance"/>, to dispose it, if it is disposable, synchronously or asynchronously.</summary>
   public void Track(object instance)
   {
      if(instance is IDisposable or IAsyncDisposable)
         _trackedInstances.Add(instance);
   }

   ///<summary>Disposes every component it keeps, for a synchronous disposal of the container or the scope.</summary>
   public void DisposeAll()
   {
      foreach(var item in _trackedInstances)
      {
         if(item is IAsyncDisposable asyncDisposable)
            //todo:urgent: blocks on DisposeAsync. Decided 2026-11-14: a synchronous Dispose throws here instead, as
            //   dev_docs/TODO/container-disposal-of-async-only-components.md says (Magnus, 2026-11-24).
#pragma warning disable VSTHRD002 // A synchronous Dispose of a component that is only asynchronously disposable.
            asyncDisposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
         else
            (item as IDisposable)?.Dispose();
      }
   }

   ///<summary>Disposes every component it keeps, asynchronously where the component can be, for an asynchronous disposal of the<br/>
   /// container or the scope: each await resumes on the thread pool, even when a component's disposal completes on another thread.</summary>
   public async ValueTask DisposeAllAsync()
   {
      foreach(var item in _trackedInstances)
      {
         if(item is IAsyncDisposable asyncDisposable)
            await asyncDisposable.DisposeAsync().caf();
         else
            (item as IDisposable)?.Dispose();
      }
   }
}
