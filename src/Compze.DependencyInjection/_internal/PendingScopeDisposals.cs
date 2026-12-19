using System.Runtime.ExceptionServices;
using Compze.SystemBX;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.DependencyInjection._internal;

///<summary>The asynchronous disposals of scopes that a synchronous run of a unit of work began, and couldn't await: those of the scopes<br/>
/// whose components require asynchronous cleanup. The container they belong to finishes them before it disposes the components of<br/>
/// its root, which they may depend on, and reports what they failed on.</summary>
///<remarks>Every container has its own, which a clone or a child container doesn't share. A disposal that succeeds is forgotten as it<br/>
/// completes: one that fails is kept, for the container's disposal to report.</remarks>
sealed class PendingScopeDisposals
{
   readonly IThreadShared<List<Task>> _disposals = IThreadShared.New(new List<Task>());

   ///<summary>Has the container finish <paramref name="disposal"/>, a scope's, before it disposes its own components.</summary>
   internal void Add(Task disposal)
   {
      if(disposal.IsCompletedSuccessfully) return;
      _disposals.Locked(it => it.Add(disposal));
      _ = ForgetAfterSuccessAsync(disposal);
   }

   ///<summary>Throws an <see cref="InvalidOperationException"/> while a disposal is still running: a synchronous disposal of the container<br/>
   /// can't wait for it.</summary>
   internal void AssertAllFinished() => _disposals.Locked(disposals =>
   {
      if(disposals.Any(it => !it.IsCompleted))
         throw new InvalidOperationException($"A synchronous run's scope is still disposing asynchronously. Use {nameof(IAsyncDisposable.DisposeAsync)} on the container. Nothing has been disposed by the container.");
   });

   ///<summary>Throws what the disposals failed on, every one of which has finished (<see cref="AssertAllFinished"/>): one failure as<br/>
   /// itself, several as an <see cref="AggregateException"/>.</summary>
   internal void ThrowWhatTheyFailedOn()
   {
      var failures = new FailureGatherer();
      foreach(var disposal in TakeAll())
         failures.Run(() => ThrowWhatItFailedOn(disposal));
      failures.ThrowIfAny(SeveralScopeDisposalsFailed);
   }

   ///<summary>Awaits every disposal, a disposal added meanwhile too, then throws what they failed on: one failure as itself, several as<br/>
   /// an <see cref="AggregateException"/>. With none to await, it completes on the calling thread.</summary>
   internal async Task FinishAsync()
   {
      var failures = new FailureGatherer();
      while(TakeAll() is { Count: > 0 } disposals)
         foreach(var disposal in disposals)
            await failures.RunAsync(() => disposal).caf();

      failures.ThrowIfAny(SeveralScopeDisposalsFailed);
   }

   const string SeveralScopeDisposalsFailed = "Several asynchronous disposals of the scopes of synchronous runs failed.";

   async Task ForgetAfterSuccessAsync(Task disposal)
   {
      await disposal.caf(ConfigureAwaitOptions.SuppressThrowing);
      if(disposal.IsCompletedSuccessfully) _disposals.Locked(it => it.Remove(disposal));
   }

   IReadOnlyList<Task> TakeAll() => _disposals.Locked(it =>
   {
      IReadOnlyList<Task> all = [..it];
      it.Clear();
      return all;
   });

   static void ThrowWhatItFailedOn(Task disposal)
   {
      if(disposal.Exception is {} failure) ExceptionDispatchInfo.Throw(failure.InnerExceptions.Single());
      if(disposal.IsCanceled) throw new TaskCanceledException(disposal);
   }
}
