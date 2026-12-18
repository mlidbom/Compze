using Compze.DependencyInjection._internal;
using Compze.Threading.Tasks;
using System.Runtime.ExceptionServices;

namespace Compze.DependencyInjection._private;

///<summary>Cleanup that a synchronous runner cannot await. Its container joins it before releasing the components<br/>
/// the scope depends on and reports failures even if cleanup has already finished.</summary>
sealed class PendingScopeDisposal(Task disposal) : IStopBeforeDisposal
{
   readonly Task _disposal = disposal;

   public void AssertStopped()
   {
      if(!_disposal.IsCompleted)
         throw new InvalidOperationException($"A synchronous runner's scope is still disposing asynchronously. Use {nameof(IAsyncDisposable.DisposeAsync)} on the container. Nothing has been disposed by the container.");
   }

   public void ReportFailuresLeftForDisposal()
   {
      if(_disposal.Exception is {} failure) ExceptionDispatchInfo.Throw(failure.InnerExceptions.Single());
      if(_disposal.IsCanceled) throw new TaskCanceledException(_disposal);
   }

   public Task StopForTheContainersDisposalAsync() => _disposal;

   internal async Task ForgetAfterSuccessAsync(Action forget)
   {
      await _disposal.caf(ConfigureAwaitOptions.SuppressThrowing);
      if(_disposal.IsCompletedSuccessfully) forget();
   }
}
